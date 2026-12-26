namespace Selfcraft.Core.World;

/// <summary>Bauplan eines Fruchtkörpers (<c>Models.Mushrooms.cs</c>).</summary>
public enum ShroomShape : byte
{
    /// <summary>Halbkugeliger Hut auf schlankem Stiel.</summary>
    Dome,
    /// <summary>Breiter, flach gewölbter Schirm.</summary>
    Shield,
    /// <summary>Teller mit eingesenkter Mitte (Täublinge, Milchlinge).</summary>
    Dish,
    /// <summary>Spitzer Kegel.</summary>
    Cone,
    /// <summary>Hohe Glocke mit kleiner Spitze.</summary>
    Bell,
    /// <summary>Kleiner runder Hut.</summary>
    Button,
    /// <summary>Flacher Hut mit gewelltem Rand.</summary>
    Wavy,
    /// <summary>Dickes Polster auf bauchigem Stiel (Röhrlinge).</summary>
    Cushion,
    /// <summary>Trichter mit welligem Rand.</summary>
    Funnel,
    /// <summary>Tiefe, dünne Trompete.</summary>
    Trumpet,
    /// <summary>Eiförmige Wabe auf hohlem Stiel (Morcheln).</summary>
    Comb,
    /// <summary>Herabgeschlagene Lappen auf geripptem Stiel (Lorcheln).</summary>
    Saddle,
    /// <summary>Kugel ohne Stiel.</summary>
    Ball,
    /// <summary>Ei, das aus einer hellen Hülle schaut.</summary>
    Egg,
    /// <summary>Unförmiger Klumpen, nach oben breiter.</summary>
    Lump,
    /// <summary>Fächer dachziegelartig übereinander am Stamm.</summary>
    Shelves,
    /// <summary>Huf am Stamm, nach unten breiter.</summary>
    Hoof,
    /// <summary>Dicke Zunge am Stamm.</summary>
    Tongue,
    /// <summary>Hängende Stacheln am Stamm.</summary>
    Beard,
}

/// <summary>Zeichnung der Hutoberfläche (<c>TextureAtlas.Mushrooms.cs</c>), auf die Hutmitte ausgerichtet.</summary>
public enum ShroomSkin : byte { Plain, Dots, PaleRim, Pits, Leather, Zones, Quilt, Scales, Fibers, Lacquer, Tufts, Wrinkles, Hair }

/// <summary>Unterseite des Huts, für mehrere Arten gemeinsam.</summary>
public enum ShroomUnder : byte { CreamGills, YellowPores, EggRidges, SulphurPores, OrangeGills, BlueGills, VioletGills, PinkGills, DarkGills, RustGills, RedPores, PinkPores, Ash, None }

/// <summary>Stiel, für mehrere Arten gemeinsam.</summary>
public enum ShroomStalk : byte { White, Cream, Egg, Orange, Blue, Violet, Pink, Straw, Brown, Ash, Scabers, BrownNet, RedNet, BlueStain, None }

/// <summary>Kleine Teile, die vom Hut abstehen: helle Schuppen, rote oder goldene Tropfen.</summary>
public enum ShroomBit : byte { Wart, RedDrop, GoldDrop, None }

/// <summary>Wie eine Gruppe zusammensteht: ein großer mit kleinen darum, ein Büschel aus einem Fuß, oder lose verteilt.</summary>
public enum ShroomGroup : byte { Family, Tuft, Loose }

/// <summary>
/// Wie eine Art aussieht. Maße in Pixeln (16 je Block), größer als in der Natur, damit man sie im Gras findet.
/// </summary>
/// <param name="Cap">Halber Durchmesser des Huts.</param>
/// <param name="Dome">Höhe des Huts.</param>
/// <param name="Stem">Höhe des Stiels.</param>
/// <param name="Thick">Halbe Dicke des Stiels.</param>
/// <param name="Least">So viele stehen mindestens beieinander.</param>
/// <param name="Most">So viele höchstens.</param>
/// <param name="Base">Farbe des Huts.</param>
/// <param name="Deep">Dunkle Stellen: Mitte, Gruben, Risse.</param>
/// <param name="Pale">Helle Stellen: Rand, Tupfen.</param>
/// <param name="Cup">Der Stiel steckt unten in einer hellen Hülle.</param>
/// <param name="Tilt">So steil stehen die Fächer am Stamm nach oben (Grad).</param>
public sealed record ShroomLook(ShroomShape Shape, float Cap, float Dome, float Stem, float Thick, int Least, int Most, ShroomSkin Skin,
    (int R, int G, int B) Base, (int R, int G, int B) Deep, (int R, int G, int B) Pale, ShroomUnder Under, ShroomStalk Stalk, bool Ring = false, bool Bulb = false, bool Cup = false,
    ShroomBit Bit = ShroomBit.None, ShroomGroup Group = ShroomGroup.Family, float Tilt = 3);

/// <summary>
/// Körper und Farben der Arten nach ihrem Schlüssel (<see cref="Mushroom.Key"/>); alle Maße sind eigene. Jede sieht aus wie in der Natur und anders als alle übrigen: Am Aussehen muss
/// man sie wiedererkennen, was sie bewirkt, verrät es nicht.
/// </summary>
public static class ShroomLooks
{
    public static ShroomLook Of(Mushroom kind) => ByKey[kind.Key];

    private static readonly Dictionary<string, ShroomLook> ByKey = new()
    {
        // unter Bäumen
        ["bolete"] = new(ShroomShape.Cushion, 4.2f, 3.2f, 4.4f, 1.35f, 1, 2, ShroomSkin.PaleRim, (136, 90, 56), (108, 68, 42), (206, 178, 136), ShroomUnder.YellowPores, ShroomStalk.Cream),
        ["fly_agaric"] = new(ShroomShape.Dome, 4.1f, 3.4f, 5.4f, 0.95f, 2, 3, ShroomSkin.Dots, (178, 38, 28), (148, 26, 20), (242, 234, 212), ShroomUnder.CreamGills, ShroomStalk.White, Ring: true, Bulb: true, Bit: ShroomBit.Wart),
        ["chanterelle"] = new(ShroomShape.Funnel, 2.9f, 0.7f, 3.6f, 0.75f, 3, 5, ShroomSkin.Plain, (226, 166, 58), (196, 130, 40), (240, 202, 112), ShroomUnder.EggRidges, ShroomStalk.Egg),
        ["morel"] = new(ShroomShape.Comb, 1.9f, 6.8f, 2.4f, 1.0f, 1, 3, ShroomSkin.Pits, (164, 130, 86), (84, 60, 40), (208, 180, 132), ShroomUnder.None, ShroomStalk.Cream),
        ["black_trumpet"] = new(ShroomShape.Trumpet, 2.4f, 0.7f, 5.6f, 0.7f, 4, 5, ShroomSkin.Fibers, (62, 50, 44), (20, 16, 15), (104, 88, 78), ShroomUnder.Ash, ShroomStalk.Ash),
        ["saffron_milkcap"] = new(ShroomShape.Dish, 3.8f, 1.7f, 2.6f, 1.1f, 2, 3, ShroomSkin.Zones, (214, 128, 66), (172, 84, 42), (232, 172, 112), ShroomUnder.OrangeGills, ShroomStalk.Orange),
        ["indigo_milkcap"] = new(ShroomShape.Dish, 3.9f, 1.8f, 3.0f, 1.15f, 1, 3, ShroomSkin.Zones, (76, 104, 168), (46, 70, 134), (150, 172, 208), ShroomUnder.BlueGills, ShroomStalk.Blue),
        ["green_russula"] = new(ShroomShape.Dish, 3.9f, 2.1f, 4.4f, 1.2f, 1, 3, ShroomSkin.Quilt, (120, 152, 92), (88, 122, 68), (196, 206, 158), ShroomUnder.CreamGills, ShroomStalk.White),
        ["orange_bolete"] = new(ShroomShape.Cushion, 3.4f, 2.8f, 7.2f, 1.15f, 1, 2, ShroomSkin.Plain, (184, 84, 40), (156, 62, 30), (204, 116, 66), ShroomUnder.CreamGills, ShroomStalk.Scabers),
        ["violet_webcap"] = new(ShroomShape.Dome, 3.6f, 2.7f, 4.8f, 1.15f, 1, 3, ShroomSkin.Fibers, (92, 62, 126), (62, 38, 94), (130, 100, 162), ShroomUnder.VioletGills, ShroomStalk.Violet, Bulb: true),
        ["witch_hat"] = new(ShroomShape.Cone, 2.6f, 4.8f, 4.6f, 0.55f, 2, 4, ShroomSkin.Plain, (212, 92, 36), (146, 38, 24), (232, 164, 62), ShroomUnder.OrangeGills, ShroomStalk.Egg),
        ["almond_mushroom"] = new(ShroomShape.Shield, 4.0f, 2.1f, 5.4f, 0.95f, 2, 3, ShroomSkin.Scales, (212, 184, 140), (144, 90, 56), (232, 214, 180), ShroomUnder.DarkGills, ShroomStalk.White, Ring: true),
        ["straw_mushroom"] = new(ShroomShape.Egg, 2.2f, 5.4f, 0, 0, 3, 5, ShroomSkin.Fibers, (112, 98, 90), (66, 56, 54), (164, 150, 138), ShroomUnder.None, ShroomStalk.White, Group: ShroomGroup.Loose),
        ["lobster_mushroom"] = new(ShroomShape.Lump, 3.6f, 1.6f, 4.2f, 1.7f, 1, 2, ShroomSkin.Scales, (208, 84, 40), (168, 52, 26), (232, 148, 100), ShroomUnder.None, ShroomStalk.None),
        ["honey_fungus"] = new(ShroomShape.Button, 1.9f, 1.5f, 5.0f, 0.42f, 5, 7, ShroomSkin.Scales, (200, 156, 88), (96, 60, 32), (224, 194, 132), ShroomUnder.CreamGills, ShroomStalk.Straw, Group: ShroomGroup.Tuft),
        ["gold_cap"] = new(ShroomShape.Bell, 3.0f, 2.6f, 6.4f, 0.55f, 2, 3, ShroomSkin.PaleRim, (200, 148, 66), (170, 104, 34), (242, 230, 194), ShroomUnder.DarkGills, ShroomStalk.BlueStain, Ring: true),
        ["bitter_bolete"] = new(ShroomShape.Cushion, 4.0f, 2.1f, 5.8f, 1.15f, 1, 3, ShroomSkin.Leather, (188, 146, 82), (150, 108, 54), (206, 168, 106), ShroomUnder.PinkPores, ShroomStalk.BrownNet),
        ["gold_drop_milkcap"] = new(ShroomShape.Dish, 3.0f, 1.5f, 4.6f, 0.7f, 2, 4, ShroomSkin.Zones, (220, 178, 150), (192, 134, 104), (238, 214, 192), ShroomUnder.CreamGills, ShroomStalk.White, Bit: ShroomBit.GoldDrop),
        ["devils_tooth"] = new(ShroomShape.Lump, 3.8f, 1.6f, 1.6f, 2.2f, 1, 2, ShroomSkin.Leather, (230, 204, 198), (196, 132, 126), (242, 224, 218), ShroomUnder.None, ShroomStalk.None, Bit: ShroomBit.RedDrop),
        ["jack_o_lantern"] = new(ShroomShape.Dish, 2.5f, 1.3f, 6.2f, 0.6f, 4, 5, ShroomSkin.Plain, (224, 100, 26), (190, 70, 18), (238, 136, 48), ShroomUnder.OrangeGills, ShroomStalk.Orange, Group: ShroomGroup.Tuft),
        ["elfin_saddle"] = new(ShroomShape.Saddle, 2.9f, 3.2f, 6.0f, 1.25f, 1, 3, ShroomSkin.Leather, (92, 92, 104), (62, 62, 74), (130, 130, 142), ShroomUnder.None, ShroomStalk.White),
        ["sickener"] = new(ShroomShape.Dish, 3.5f, 2.1f, 4.6f, 1.05f, 2, 3, ShroomSkin.Plain, (204, 48, 58), (176, 30, 42), (230, 118, 116), ShroomUnder.CreamGills, ShroomStalk.White),
        ["earthball"] = new(ShroomShape.Ball, 2.7f, 4.4f, 0, 0, 2, 4, ShroomSkin.Scales, (196, 164, 96), (118, 86, 46), (216, 192, 130), ShroomUnder.None, ShroomStalk.None, Group: ShroomGroup.Loose),
        ["devils_bolete"] = new(ShroomShape.Cushion, 4.2f, 2.7f, 4.8f, 2.0f, 1, 2, ShroomSkin.Leather, (186, 186, 160), (154, 152, 124), (206, 206, 184), ShroomUnder.RedPores, ShroomStalk.RedNet),
        ["laughing_gym"] = new(ShroomShape.Dome, 4.0f, 3.2f, 4.8f, 1.2f, 2, 3, ShroomSkin.Fibers, (204, 148, 72), (166, 98, 42), (228, 190, 120), ShroomUnder.RustGills, ShroomStalk.Egg, Ring: true, Group: ShroomGroup.Tuft),
        ["death_cap"] = new(ShroomShape.Dome, 3.7f, 2.8f, 6.6f, 0.8f, 1, 3, ShroomSkin.Fibers, (140, 148, 86), (102, 114, 58), (204, 206, 160), ShroomUnder.CreamGills, ShroomStalk.White, Ring: true, Cup: true),
        // auf der Wiese
        ["field_mushroom"] = new(ShroomShape.Button, 2.8f, 2.0f, 3.8f, 0.85f, 3, 4, ShroomSkin.Fibers, (230, 216, 196), (186, 154, 120), (240, 232, 218), ShroomUnder.PinkGills, ShroomStalk.White, Group: ShroomGroup.Loose),
        ["puffball"] = new(ShroomShape.Ball, 4.9f, 8.6f, 0, 0, 1, 2, ShroomSkin.Leather, (232, 227, 214), (206, 197, 176), (250, 247, 238), ShroomUnder.None, ShroomStalk.None),
        ["wine_cap"] = new(ShroomShape.Shield, 4.7f, 2.5f, 5.0f, 1.25f, 1, 2, ShroomSkin.Plain, (128, 58, 54), (98, 38, 38), (166, 98, 88), ShroomUnder.DarkGills, ShroomStalk.White, Ring: true),
        ["liberty_cap"] = new(ShroomShape.Cone, 1.3f, 3.0f, 6.4f, 0.32f, 4, 6, ShroomSkin.Fibers, (182, 158, 108), (128, 102, 62), (206, 188, 146), ShroomUnder.DarkGills, ShroomStalk.Straw, Group: ShroomGroup.Loose),
        ["wavy_cap"] = new(ShroomShape.Wavy, 3.1f, 1.6f, 5.4f, 0.5f, 3, 5, ShroomSkin.PaleRim, (186, 122, 62), (150, 90, 42), (234, 206, 158), ShroomUnder.RustGills, ShroomStalk.BlueStain, Group: ShroomGroup.Loose),
        ["blue_meanie"] = new(ShroomShape.Button, 1.6f, 1.7f, 7.0f, 0.36f, 3, 5, ShroomSkin.Leather, (186, 190, 192), (128, 146, 166), (216, 218, 218), ShroomUnder.DarkGills, ShroomStalk.BlueStain, Group: ShroomGroup.Loose),
        ["fools_conecap"] = new(ShroomShape.Cone, 1.8f, 2.4f, 4.2f, 0.36f, 3, 5, ShroomSkin.Wrinkles, (140, 78, 40), (92, 48, 24), (176, 116, 66), ShroomUnder.RustGills, ShroomStalk.Brown, Ring: true, Group: ShroomGroup.Loose),
        // am Stamm
        ["bearded_tooth"] = new(ShroomShape.Beard, 3.6f, 6.5f, 0, 0, 1, 1, ShroomSkin.Hair, (234, 229, 216), (204, 194, 172), (248, 246, 238), ShroomUnder.None, ShroomStalk.None),
        ["oyster"] = new(ShroomShape.Shelves, 3.8f, 1.2f, 0, 0, 3, 5, ShroomSkin.Plain, (136, 138, 148), (100, 102, 114), (182, 182, 186), ShroomUnder.CreamGills, ShroomStalk.None, Tilt: 9),
        ["pink_oyster"] = new(ShroomShape.Shelves, 3.2f, 0.7f, 0, 0, 5, 5, ShroomSkin.Plain, (222, 132, 146), (198, 96, 116), (240, 184, 190), ShroomUnder.PinkGills, ShroomStalk.None, Tilt: 26),
        ["dryads_saddle"] = new(ShroomShape.Shelves, 6.4f, 1.2f, 0, 0, 1, 2, ShroomSkin.Scales, (214, 180, 120), (112, 72, 42), (230, 206, 152), ShroomUnder.YellowPores, ShroomStalk.None, Tilt: 4),
        ["tinder_fungus"] = new(ShroomShape.Hoof, 4.4f, 5.6f, 0, 0, 1, 3, ShroomSkin.Zones, (134, 130, 128), (72, 66, 64), (186, 150, 108), ShroomUnder.None, ShroomStalk.None),
        ["sulphur_shelf"] = new(ShroomShape.Shelves, 4.2f, 0.9f, 0, 0, 4, 5, ShroomSkin.Zones, (240, 146, 44), (214, 104, 26), (250, 218, 96), ShroomUnder.SulphurPores, ShroomStalk.None),
        ["reishi"] = new(ShroomShape.Shelves, 4.4f, 1.3f, 3.2f, 0.9f, 1, 2, ShroomSkin.Lacquer, (146, 48, 28), (98, 24, 18), (236, 204, 140), ShroomUnder.CreamGills, ShroomStalk.None, Tilt: 2),
        ["shiitake"] = new(ShroomShape.Button, 2.6f, 1.7f, 2.0f, 0.6f, 3, 4, ShroomSkin.Tufts, (116, 76, 48), (86, 54, 34), (232, 214, 180), ShroomUnder.CreamGills, ShroomStalk.Straw),
        ["liver_mushroom"] = new(ShroomShape.Tongue, 4.2f, 3.0f, 0, 0, 1, 2, ShroomSkin.Fibers, (142, 38, 38), (102, 22, 26), (182, 78, 70), ShroomUnder.PinkPores, ShroomStalk.None),
        ["deer_ear"] = new(ShroomShape.Shelves, 3.6f, 0.8f, 0, 0, 3, 4, ShroomSkin.Fibers, (126, 104, 88), (88, 68, 56), (206, 190, 168), ShroomUnder.Ash, ShroomStalk.None, Tilt: 34),
        ["pink_bonnet"] = new(ShroomShape.Bell, 1.8f, 2.2f, 3.6f, 0.36f, 4, 5, ShroomSkin.Plain, (216, 122, 152), (184, 84, 120), (240, 186, 204), ShroomUnder.PinkGills, ShroomStalk.Pink),
        ["funeral_bell"] = new(ShroomShape.Button, 1.8f, 1.4f, 3.4f, 0.38f, 5, 6, ShroomSkin.PaleRim, (132, 80, 42), (92, 52, 28), (204, 158, 98), ShroomUnder.RustGills, ShroomStalk.Brown, Ring: true),
    };
}
