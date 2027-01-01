using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Ein Stück um den Unterarm in der Ich-Sicht: Dicke als Vielfaches der Armdicke, von/bis als Abstand von der Schulter nach vorn.
/// Ein Plättchen oder Niet liegt neben der Armachse: <paramref name="Height"/> (0 = so breit wie hoch) ist die Höhe, <paramref name="X"/>
/// der Abstand nach außen und <paramref name="Y"/> der nach oben, beides als Vielfaches der Armdicke.
/// </summary>
internal readonly record struct ArmRing(float Width, float Start, float End, Color Color, float Grain = 1, FigurePattern Pattern = FigurePattern.None,
    float Height = 0, float X = 0, float Y = 0, int Only = 0, float Taper = 1); // Only: nur an diesem Arm (1 rechts, −1 links), 0 an beiden; Taper: so viel schmaler ist das vordere Ende

/// <summary>Womit der Arm in der Ich-Sicht angezogen ist; die Hand ist bloß oder steckt in einem Panzerhandschuh (etwas größer).</summary>
internal readonly record struct ArmDress(List<ArmRing> Rings, Color Hand, float HandGrain, float HandGrow, FigurePattern Pattern = FigurePattern.None);

/// <summary>
/// Was an einer Stelle der Rüstung steckt: Polster (Leinen oder Fell), Kette und die äußere Schicht je aus einem Metall; null =
/// nichts. Außen sitzt Platte, Schuppen, Lamellen oder Brigantine (<see cref="Form"/>); beim Visier ist es dessen Metall. Gehärtetes
/// Leder (<see cref="IsLeather"/>) ist kein Metall: dort bleibt <see cref="Outer"/> leer, die äußere Schicht zeigt <see cref="HasOuter"/>.
/// </summary>
internal readonly record struct SpotArmor(ArmorStuff? Padding, ToolMaterial? Chain, ToolMaterial? Outer, ArmorForm Form = ArmorForm.Plate,
    ArmorStuff Hide = ArmorStuff.Leather, Dye? Tint = null)
{
    public bool Any => Padding is not null || Chain is not null || HasOuter;

    /// <summary>Außen sitzt gehärtetes Leder (Lederharnisch, Lederhaube …) oder Bärenfell in denselben Formen, kein Metall.</summary>
    public bool IsLeather => Form is ArmorForm.Leather or ArmorForm.Pelt;

    /// <summary>Außen sitzt Bärenfell (<see cref="Hide"/>).</summary>
    public bool IsPelt => Form == ArmorForm.Pelt;

    /// <summary>Es gibt eine äußere Schicht, aus Metall oder aus Leder.</summary>
    public bool HasOuter => Outer is not null || IsLeather || IsLate;

    /// <summary>Außen sitzt eine der späten Rüstungen (Paket Epochs, <see cref="Hide"/>): kein Metall der Werkzeuge, eigene Formen.</summary>
    public bool IsLate => Form is ArmorForm.Splinter or ArmorForm.Welding or ArmorForm.Ballistic or ArmorForm.Diving or ArmorForm.Titan || Form == ArmorForm.Visor && ArmorParts.IsLate(Hide);

    /// <summary>Das Polster zeigt sich nur, wo keine Kette darüberliegt.</summary>
    public ArmorStuff? ShownPadding => Chain is null ? Padding : null;

    /// <summary>Die Platte, wenn außen eine sitzt (sonst null, auch bei den anderen Bauarten).</summary>
    public ToolMaterial? Plate => Form == ArmorForm.Plate ? Outer : null;
}

/// <summary>Die Rüstung an allen acht Stellen, dazu Visier und Helmzier, aus der flachen Teileliste (<see cref="ArmorRules.Parts"/>).</summary>
internal readonly struct ArmorSet
{
    private readonly SpotArmor[]? _spots;

    private ArmorSet(SpotArmor[] spots, ArmorStuff? crest)
    {
        _spots = spots;
        Crest = crest;
    }

    public SpotArmor this[ArmorSpot spot] => _spots is null ? default : _spots[(int)spot];

    /// <summary>Woraus die Helmzier ist (Leinen, Fell oder Knochen), oder nichts.</summary>
    public ArmorStuff? Crest { get; }

    public static ArmorSet Of(IReadOnlyList<ItemStack>? parts)
    {
        if (parts is null || parts.Count == 0) return default;
        var spots = new SpotArmor[ArmorParts.Spots];
        ArmorStuff? crest = null;
        foreach (var part in parts)
        {
            if (ArmorParts.Info(part.Id) is not { } info) continue;
            if (info.Form == ArmorForm.Crest)
            {
                crest = info.Stuff;
                continue;
            }
            ref var s = ref spots[(int)info.Spot];
            var metal = info.Stuff == ArmorStuff.Wood ? PlayerShapes.WoodScales : ArmorParts.MetalOf(info.Stuff) is { } m ? ToolMaterials.Get(m) : null;
            s = info.Layer switch
            {
                ArmorLayer.Padding => s with { Padding = info.Stuff, Tint = Wardrobe.DyeOf(part) },
                ArmorLayer.Chain => s with { Chain = metal },
                _ => s with { Outer = metal, Form = info.Form, Hide = info.Stuff },
            };
        }
        return new ArmorSet(spots, crest);
    }
}

/// <summary>
/// Die Rüstung aus Teilen (Rüstungs-Baukasten) über der Kleidung: je Stelle die äußerste Schicht, die Kette schaut vor, wo die
/// Platte nicht deckt, das Polster (gestepptes Leinen oder Fell) zeigt sich ohne Kette. Die Platten haben je Metall eigene Formen
/// (<see cref="ToolStyle"/>): Kupferzeit mit genieteter Kappe, getriebener Brustscheibe an Lederriemen und einzelnen Platten; Antike
/// mit Helmbusch, Muskelpanzer, Lederstreifen und Beinschienen; Frühmittelalter mit Nasalhelm, Spangen und Nieten; Spätmittelalter
/// mit geschlossenem Helm und Plattenharnisch. Statt der Platte können Schuppen, Lamellen oder Brigantine außen sitzen
/// (PlayerModel.ArmorForms.cs, die Helme dazu samt Visier und Helmzier in PlayerModel.ArmorHelms.cs).
/// </summary>
internal static partial class PlayerShapes
{
    private static readonly Color Plume = new(0.74f, 0.1f, 0.08f);
    private static readonly Color Slit = new(0.06f, 0.05f, 0.05f);
    private static readonly Color Strap = new(0.46f, 0.25f, 0.14f); // Lederstreifen der Antike
    private static readonly Color Quilted = new(0.76f, 0.69f, 0.53f); // Polster aus ungebleichtem Leinen
    private static readonly Color Stitch = new(0.47f, 0.39f, 0.27f); // Steppnähte
    private static readonly Color PadFur = new(0.53f, 0.37f, 0.23f);

    // Jede Schicht steht so weit über dem, was die Kleidung an der Stelle aufträgt; so liegen Polster, Kette und Platte nie ineinander.
    private const float PadOver = 0.012f, ChainOver = 0.018f, PlateOver = 0.024f;

    private static Color MetalColor(ToolMaterial m) => new(m.Color.R / 255f, m.Color.G / 255f, m.Color.B / 255f);

    /// <summary>Farbe einer Platte; polierter Stahl etwas dunkler, sonst ginge er im Licht unter.</summary>
    private static Color PlateColor(ToolMaterial m) => m.Style == ToolStyle.Refined ? MetalColor(m).Darkened(0.07f) : MetalColor(m);

    private static (Color Color, float Grain, FigurePattern Pattern) PadCloth(ArmorStuff stuff, Dye? tint = null) =>
        stuff == ArmorStuff.Fur ? (PadFur, 0.8f, FigurePattern.Fur) : (tint is { } d ? PadTone(d) : Quilted, 1f, FigurePattern.None);

    /// <summary>Saum und Nähte; am gefärbten Polster dunkler als sein Tuch.</summary>
    private static Color PadTrim(ArmorStuff stuff, Dye? tint = null) => stuff == ArmorStuff.Fur ? FurTrim : tint is { } d ? PadTone(d).Darkened(0.38f) : Stitch;

    private static Color PadTone(Dye d)
    {
        var (r, g, b) = Wardrobe.ToneOf(d);
        return new Color(r / 255f, g / 255f, b / 255f);
    }

    /// <summary>Was die Kleidung am Rumpf aufträgt (auch der Hosenbund, den die Rüstung überdeckt).</summary>
    private static float TorsoUnder(Outfit o) => MathF.Max(MathF.Max(TorsoThick(o.Shirt), TorsoThick(o.Coat)), LegThick(o.Trousers));

    /// <summary>Wie weit eine Schicht am Unterschenkel abstehen muss: über Hose und Schaftstiefel.</summary>
    private static float ShinOver(Outfit o, float over) => MathF.Max(LegThick(o.Trousers) + over, FootThick(o.Shoes) + over - 0.006f);

    /// <summary>
    /// Nur die Rüstung, ohne Körper und Kleidung, in Ruhelage: was auf dem Rüstungsständer hängt, mit denselben Formen wie an der
    /// Figur.
    /// </summary>
    /// <param name="worn">Kleidung je Feld von <see cref="ArmorRules"/> (Schneiderpuppe); am Rüstungsständer nichts.</param>
    public static List<Cuboid> Mannequin(BodyBuild build, IReadOnlyList<ItemStack> parts, IReadOnlyList<ushort> worn)
    {
        var b = new Builder();
        var f = FrameOf(build);
        var o = Outfit.Of(worn, parts);
        bool dressed = false;
        foreach (ushort id in worn) dressed |= id != 0;
        if (!dressed)
        {
            HeadArmor(b, f, o);
            BodyArmor(b, f, o);
            LegArmor(b, f, o);
            return Separate(b.List, build);
        }
        Headgear(b, f, o); // in derselben Reihenfolge wie an der Figur (Build)
        if (!CoverOf(o).Face) FaceWear(b, o);
        Headlamp(b, o);
        TorsoClothing(b, f, o);
        LegClothing(b, f, o);
        FootClothing(b, f, o);
        BodyArmor(b, f, o);
        LegArmor(b, f, o);
        WaistWear(b, f, o);
        ShoulderWear(b, f, o);
        HandWear(b, f, o);
        Jewels(b, f, o);
        EmblemWear(b, f, o);
        return Separate(b.List, build);
    }

    // ---------------- Kopf (Maße des Kopfes, um HeadRise gehoben) ----------------

    private static void HeadArmor(Builder b, Frame f, Outfit o)
    {
        var helm = o.Armor[ArmorSpot.Helm];
        void OnHead() => b.On(Bone.Body, new Vector3(0, -HeadRise, 0));
        OnHead();
        if (helm.ShownPadding is { } stuff) PaddedCoif(b, stuff, !helm.HasOuter, helm.Tint);
        if (helm.Chain is { } chain) MailCoif(b, f, chain, TorsoOver(o), helm.HasOuter);
        OnHead();
        var visor = o.Armor[ArmorSpot.Visor].Outer;
        var crest = o.Armor.Crest;
        Ring[] crown;
        if (o.Armor[ArmorSpot.Visor] is { IsLate: true } face) LateFace(b, face.Hide); // PlayerModel.ArmorEpochs.cs
        if (helm.IsLate)
        {
            crown = LateHelmet(b, f, helm.Hide, TorsoOver(o));
            OnHead();
        }
        else if (helm.IsLeather)
        {
            int at = b.List.Count;
            crown = LeatherCap(b);
            if (helm.IsPelt)
            {
                Furry(b, at, helm.Hide);
                BearEars(b, helm.Hide);
            }
        }
        else if (helm.Outer is not { } metal) return;
        else
        {
            var c = PlateColor(metal);
            crown = helm.Form switch
            {
                ArmorForm.Scale => ScaleHelm(b, metal),
                ArmorForm.Lamellar => LamellarHelm(b, metal),
                ArmorForm.Brigandine => BrigandineCap(b, metal),
                _ => metal.Style switch
                {
                    ToolStyle.Hammered => RivetedCap(b, c),
                    ToolStyle.Cast => CrestedHelmet(b, c, crest is null),
                    ToolStyle.Forged => NasalHelm(b, c, visor is null),
                    _ => ClosedHelm(b, c, visor is null),
                },
            };
        }
        if (visor is { } vm) Visor(b, vm);
        if (crest is { } cs) CrestOn(b, cs, crown);
    }

    /// <summary>Polsterhaube: gesteppte Leinenhaube oder Fellkappe über Ohren und Nacken, das Gesicht bleibt frei.</summary>
    private static void PaddedCoif(Builder b, ArmorStuff stuff, bool open, Dye? tint)
    {
        var (c, grain, pattern) = PadCloth(stuff, tint);
        var trim = PadTrim(stuff, tint);
        if (open) // unter einem Helm ohne Kuppe: sie stieße durch seine Spitze
        {
            var dome = Dome(Hug(1.772f, 0.2f, 0.191f, 0.196f), 1.908f);
            b.Round(c, grain, pattern, dome);
            b.Round(trim, grain, pattern, Hug(1.765f, 0.206f, 0.198f, 0.202f), Hug(1.794f, 0.2055f, 0.1975f, 0.2015f)); // Stirnrand
            if (stuff != ArmorStuff.Fur)
            {
                Ridge(b, dome, 0.006f, 0.003f, trim, 0);
                Ridge(b, dome, 0.0055f, 0.0024f, trim, 0, across: true);
            }
        }
        var wall = Hug(0, 0.199f, 0.1865f, 0.197f) with { Cut = 0.04f }; // so wenig gerundet, dass die Ecken des Kopfes darin bleiben
        float ear = wall.SideAt(-0.1f);
        b.Wrap(ear, 16 - ear, 0, 0.03f, c, grain, pattern, wall.AtHeight(1.48f), wall.AtHeight(1.778f)); // Ohren und Nacken
        float cheek = wall.FrontAt(0.15f), jaw = wall.SideAt(-0.07f);
        b.Wraps(cheek, jaw, 0.0008f, 0.03f, c, grain, pattern, wall.AtHeight(1.479f), wall.AtHeight(1.575f)); // Wangenklappen
        b.Wraps(cheek - 0.02f, jaw, 0.003f, 0.03f, trim, grain, pattern, wall.AtHeight(1.475f), wall.AtHeight(1.491f));
    }

    /// <summary>Kettenhaube: Ringe um Kopf, Kinn und Nacken, der Kragen liegt auf den Schultern; vorn bleibt Platz für den Bart.</summary>
    private static void MailCoif(Builder b, Frame f, ToolMaterial metal, float over, bool helmed)
    {
        var c = MetalColor(metal);
        var wall = Hug(0, helmed ? 0.2115f : 0.214f, 0.19f, helmed ? 0.211f : 0.213f);
        if (!helmed) // unter einem Helm ohne Kuppe
            b.Round(c, 0.5f, FigurePattern.Rings, Dome(Hug(1.771f, 0.2135f, 0.1995f, 0.2125f), 1.922f));
        float ear = wall.SideAt(-0.07f);
        b.Wrap(ear, 16 - ear, 0, 0.04f, c, 0.5f, FigurePattern.Rings, wall.AtHeight(1.45f), wall.AtHeight(1.776f));
        b.Round(c, 0.5f, FigurePattern.Rings, new Ring(1.436f, 0.186f, 0.18f, -0.09f, 0.002f, 0.045f), new Ring(1.494f, 0.194f, 0.187f, -0.09f, 0.002f, 0.045f)); // unter dem Kinn
        b.On(Bone.Body, Vector3.Zero);
        float wide = f.Yoke - 0.012f + over, deep = f.ChestDeep - 0.012f + over + 0.013f;
        b.Mid(wide, 1.428f, 1.49f, 0.02f, deep + 0.004f, c, 0.5f, FigurePattern.Rings);
        b.Both(f.Neck + 0.004f, wide + 0.004f, 1.432f, 1.486f, -deep, 0.034f, c, 0.5f, FigurePattern.Rings);
    }

    /// <summary>Kupferzeit: getriebene runde Kappe, oben ein abgesetztes Schild, genieteter Rand, Wangenklappen.</summary>
    private static Ring[] RivetedCap(Builder b, Color c)
    {
        var dark = c.Darkened(0.28f);
        var light = c.Lightened(0.32f);
        var none = FigurePattern.None;
        var crown = Dome(Hug(1.76f, 0.213f, 0.206f, 0.211f), 1.944f);
        b.Round(c, 0.9f, none, Slice(crown, 1.76f, 1.9f));
        b.Round(c.Darkened(0.2f), 0.9f, none, Slice(crown, 1.888f).Grow(0.003f), Slice(crown, 1.897f).Grow(0.003f)); // Treibkante
        b.Round(c.Darkened(0.07f), 0.9f, none, Slice(crown, 1.897f, 1.944f));
        var rim = Hug(1.76f, 0.2245f, 0.217f, 0.222f);
        b.Round(dark, 0.6f, none, rim.Grow(-0.003f).AtHeight(1.739f), rim.AtHeight(1.744f), rim.AtHeight(1.776f), rim.Grow(-0.004f).AtHeight(1.782f));
        foreach (float u in Spread(rim, 14)) b.Knob(rim, u, 0.011f, 0.022f, 0.007f, light);
        b.Flaps(0.186f, 0.219f, c, 0.9f, none,
            (1.532f, -0.052f, 0.002f), (1.546f, -0.08f, 0.02f), (1.6f, -0.106f, 0.044f), (1.746f, -0.118f, 0.058f));
        b.Both(0.212f, 0.2255f, 1.69f, 1.712f, -0.045f, -0.023f, light, 0);
        b.Both(0.212f, 0.2255f, 1.59f, 1.612f, -0.045f, -0.023f, light, 0);
        return crown;
    }

    /// <summary>Antike: gegossene runde Glocke mit Stirnband, Wangenschutz, ausschwingendem Nackenschirm und rotem Helmbusch.</summary>
    private static Ring[] CrestedHelmet(Builder b, Color c, bool plume)
    {
        var light = c.Lightened(0.22f);
        var none = FigurePattern.None;
        var crown = Dome(Hug(1.74f, 0.219f, 0.212f, 0.216f), 1.944f, 2.7f);
        b.Round(c, 0.25f, none, crown);
        var band = Hug(0, 0.2265f, 0.223f, 0.225f);
        b.Round(light, 0.25f, none, band.Grow(-0.003f).AtHeight(1.727f), band.AtHeight(1.733f), band.AtHeight(1.763f), band.Grow(-0.005f).AtHeight(1.769f)); // Stirnband
        var cheek = Hug(0, 0.2175f, 0.2f, 0.2175f);
        float back = cheek.SideAt(-0.055f);
        b.Wraps(cheek.FrontAt(0.166f), back, 0, 0.03f, c, 0.25f, none, cheek.AtHeight(1.618f), cheek.AtHeight(1.74f)); // Wangenklappen
        b.Wraps(cheek.FrontAt(0.138f), cheek.SideAt(-0.085f), -0.002f, 0.03f, c.Darkened(0.06f), 0.25f, none, cheek.AtHeight(1.545f), cheek.AtHeight(1.622f));
        b.Wraps(cheek.FrontAt(0.142f), cheek.SideAt(-0.112f), -0.004f, 0.028f, c.Darkened(0.06f), 0.25f, none, cheek.Grow(-0.004f).AtHeight(1.521f), cheek.AtHeight(1.548f));
        b.Wraps(cheek.FrontAt(0.134f), cheek.FrontAt(0.152f), 0.004f, 0.02f, light, 0.25f, none, cheek.AtHeight(1.53f), cheek.AtHeight(1.62f));
        // Nacken: über den Ohren kurz, hinten lang und unten ausgestellt
        var nape = Hug(0, 0.2205f, 0.2f, 0.219f);
        float ear = nape.SideAt(-0.06f);
        b.Wrap(ear, 16 - ear, 0, 0.04f, c, 0.25f, none, nape.AtHeight(1.66f), nape.AtHeight(1.742f));
        b.Wrap(4.9f, 11.1f, 0.0015f, 0.05f, c, 0.25f, none, nape.Grow(0.006f).AtHeight(1.578f), nape.AtHeight(1.62f), nape.AtHeight(1.7f));
        b.Wrap(4.8f, 11.2f, 0.002f, 0.06f, light, 0.25f, none, nape.Grow(0.026f).AtHeight(1.543f), nape.Grow(0.022f).AtHeight(1.555f), nape.Grow(0.005f).AtHeight(1.584f));
        if (!plume) return crown; // statt des roten Helmbuschs sitzt eine Helmzier darauf
        Ridge(b, crown, 0.026f, 0.014f, light, 0.25f); // Buschträger
        // der Busch: ein Bogen von der Stirn bis in den Nacken, unter der Kuppel verborgen
        b.Flap(1, -0.031f, 0.031f, Plume, 1, FigurePattern.Fur,
            (1.784f, 0.12f, 0.27f), (1.788f, -0.196f, 0.282f), (1.85f, -0.226f, 0.285f), (1.905f, -0.227f, 0.276f), (1.96f, -0.205f, 0.25f),
            (2.004f, -0.158f, 0.205f), (2.032f, -0.1f, 0.147f), (2.045f, -0.036f, 0.084f));
        b.Flap(1, -0.028f, 0.028f, Plume.Darkened(0.14f), 1, FigurePattern.Fur,
            (1.632f, 0.246f, 0.262f), (1.66f, 0.234f, 0.276f), (1.73f, 0.222f, 0.284f), (1.79f, 0.2f, 0.283f));
        return crown;
    }

    /// <summary>Frühmittelalter: spitzer Spangenhelm mit Nasenschutz (das Kettengehänge darunter ist die Kettenhaube); mit Visier ohne Nasenschutz.</summary>
    private static Ring[] NasalHelm(Builder b, Color c, bool nasal)
    {
        var dark = c.Darkened(0.32f);
        var light = c.Lightened(0.2f);
        var none = FigurePattern.None;
        // der Kegel, unten etwas bauchig, mit den Spangen über Kreuz
        Ring[] cone =
        [
            Hug(1.768f, 0.209f, 0.204f, 0.208f), new(1.815f, 0.198f, 0.194f, 0.197f, 0.1f), new(1.87f, 0.17f, 0.168f, 0.17f, 0.115f),
            Circle(1.93f, 0.124f), Circle(1.985f, 0.069f), Circle(2.022f, 0.026f),
        ];
        b.Round(c, 0.3f, none, cone);
        Ridge(b, cone, 0.02f, 0.006f, light, 0.2f);
        Ridge(b, cone, 0.019f, 0.0052f, light, 0.2f, across: true);
        b.Round(light.Lightened(0.1f), 0.2f, none, Circle(2.016f, 0.03f), Circle(2.026f, 0.034f), Circle(2.036f, 0.022f), Circle(2.048f, 0.006f)); // Spitze
        var rim = Hug(1.756f, 0.2235f, 0.217f, 0.222f);
        b.Round(dark, 0.3f, none, rim.Grow(-0.002f).AtHeight(1.731f), rim.AtHeight(1.736f), rim.AtHeight(1.774f), rim.Grow(-0.005f).AtHeight(1.781f));
        foreach (float u in Spread(rim, 14))
            if (!nasal || MathF.Abs(rim.At(u).X) > 0.04f || rim.At(u).Y > 0) b.Knob(rim, u, 0.01f, 0.02f, 0.007f, light);
        if (!nasal) return cone;
        b.Flap(1, -0.026f, 0.026f, c, 0.3f, none, (1.6f, -0.233f, -0.206f), (1.7f, -0.232f, -0.206f), (1.745f, -0.226f, -0.2f)); // Nasal
        b.Mid(0.035f, 1.58f, 1.608f, -0.236f, -0.204f, dark, 0.3f);
        return cone;
    }

    /// <summary>
    /// Spätmittelalter: ganz geschlossener Helm mit Kamm, vorgewölbtem Visier, Sehschlitz und Atemschlitzen; mit einem eigenen
    /// Visier (<paramref name="own"/> falsch) bleibt nur die Schale, davor sitzt das Teil.
    /// </summary>
    private static Ring[] ClosedHelm(Builder b, Color c, bool own)
    {
        var light = c.Lightened(0.18f);
        var dark = c.Darkened(0.22f);
        var none = FigurePattern.None;
        var crown = Dome(Hug(1.785f, 0.2235f, 0.2155f, 0.2215f), 1.958f, 2.2f);
        b.Round(c, 0.12f, none, [Hug(1.462f, 0.2165f, 0.209f, 0.2155f), Hug(1.6f, 0.2235f, 0.2155f, 0.2215f), .. crown]);
        Ridge(b, crown, 0.013f, 0.016f, light, 0.12f); // Kamm
        if (own)
        {
            var face = new Ring(0, 0.231f, 0.242f, 0.1f, 0.05f, 0.105f);
            float hinge = 2.75f;
            b.Wrap(-hinge, hinge, 0, 0.03f, c.Darkened(0.05f), 0.12f, none,
                face.Grow(-0.012f).AtHeight(1.488f), face.AtHeight(1.53f), face.AtHeight(1.7f), face.Grow(-0.004f).AtHeight(1.722f)); // Visier
            b.Round(light, 0.12f, none, // die Schnauze
                new Ring(1.502f, 0.074f, 0.24f, -0.22f, 0.002f, 0.012f), new Ring(1.545f, 0.108f, 0.276f, -0.22f, 0.002f, 0.045f),
                new Ring(1.585f, 0.112f, 0.284f, -0.22f, 0.002f, 0.05f), new Ring(1.638f, 0.104f, 0.243f, -0.22f, 0.002f, 0.012f));
            Panel(b, face, 0.014f, 0.182f, 1.652f, 1.682f, 0.0035f, Slit, 0);
            b.Wrap(-3.1f, 3.1f, 0.005f, 0.03f, light, 0.12f, none, face.AtHeight(1.704f), face.AtHeight(1.735f)); // Stirnkante
            foreach (float x in new[] { 0.136f, 0.166f }) Panel(b, face, x, x + 0.013f, 1.54f, 1.604f, 0.0035f, Slit, 0);
            b.Both(0.216f, 0.24f, 1.692f, 1.728f, -0.13f, -0.094f, dark, 0.12f);
        }
        b.Round(dark, 0.12f, none, Hug(1.424f, 0.192f, 0.186f, 0.197f), Hug(1.436f, 0.2f, 0.194f, 0.204f), Hug(1.468f, 0.206f, 0.2f, 0.207f)); // Halsreif
        return crown;
    }

    /// <summary>
    /// Ein Stück auf einer gewölbten Vorderseite, spiegelbildlich von <paramref name="x0"/> bis <paramref name="x1"/> neben der Mitte (ab 0
    /// in einem Stück); es folgt der Wölbung.
    /// </summary>
    private static void Panel(Builder b, Ring face, float x0, float x1, float y0, float y1, float lift, Color color, float grain, float sunk = 0.006f)
    {
        Ring low = face.AtHeight(y0), high = face.AtHeight(y1);
        if (x0 <= 0) b.Wrap(-face.FrontAt(x1), face.FrontAt(x1), lift, sunk, color, grain, FigurePattern.None, low, high);
        else b.Wraps(face.FrontAt(x0), face.FrontAt(x1), lift, sunk, color, grain, FigurePattern.None, low, high);
    }

    // ---------------- Rumpf ----------------

    private static void BodyArmor(Builder b, Frame f, Outfit o)
    {
        TorsoArmor(b, f, o);
        for (int side = -1; side <= 1; side += 2) ArmArmor(b, f, o, side);
        b.On(Bone.Body, Vector3.Zero);
    }

    private static void TorsoArmor(Builder b, Frame f, Outfit o)
    {
        var chest = o.Armor[ArmorSpot.Chest];
        float under = TorsoUnder(o);
        b.On(Bone.Body, Vector3.Zero);
        if (chest.ShownPadding is { } stuff) PaddedDoublet(b, f, under + PadOver, stuff, chest.Tint);
        var thighs = o.Armor[ArmorSpot.Thighs]; // über Schenkelkette oder -rüstung endet das Hemd kurz, sonst sähe man sie kaum
        bool shortHem = thighs.Chain is not null || thighs.HasOuter;
        if (chest.Chain is { } chain) MailShirt(b, f, under + ChainOver, chain, !chest.HasOuter, shortHem);
        if (chest.IsLate)
        {
            LateTorso(b, f, under + PlateOver, chest.Hide, shortHem);
            return;
        }
        if (chest.IsLeather)
        {
            int at = b.List.Count;
            TorsoLeather(b, f, under + PlateOver, shortHem);
            if (chest.IsPelt)
            {
                Furry(b, at, chest.Hide);
                BearCollar(b, f, o, under + PlateOver, chest.Hide);
            }
            return;
        }
        if (chest.Form == ArmorForm.Makeshift)
        {
            MakeshiftChest(b, f, under + PadOver);
            return;
        }
        if (chest.Outer is not { } metal) return;
        b.On(Bone.Body, Vector3.Zero);
        float g = under + PlateOver;
        if (chest.Form != ArmorForm.Plate)
        {
            TorsoForm(b, f, g, chest.Form, metal, shortHem);
            return;
        }
        var c = PlateColor(metal);
        switch (metal.Style)
        {
            case ToolStyle.Hammered: BreastDisc(b, f, g, c); break;
            case ToolStyle.Cast: MuscleCuirass(b, f, g, c); break;
            case ToolStyle.Forged: BandedCuirass(b, f, g, c); break;
            default: PlateCuirass(b, f, g, c); break;
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Wie <see cref="Front"/>, aber auf dem Rücken.</summary>
    private static void Back(Builder b, Frame f, float g, float x0, float x1, float y0, float y1, float lift, Color color, float grain = 1)
    {
        Span<(float Low, float High, float Deep)> parts =
        [
            (0.8f, 1.117f, f.WaistDeep), (1.117f, 1.378f, f.ChestDeep), (1.378f, 1.5f, f.ChestDeep - 0.012f),
        ];
        foreach (var (low, high, deep) in parts)
        {
            float from = MathF.Max(y0, low), to = MathF.Min(y1, high);
            if (to - from < 0.001f) continue;
            float z = deep + g + lift;
            b.Box(x0, x1, from, to, z - 0.016f, z, color, grain);
        }
    }

    /// <summary>Wams: dickes Polster um den Rumpf bis über die Hüften, Leinen in Steppnähten, Fell mit hellem Saum.</summary>
    private static void PaddedDoublet(Builder b, Frame f, float g, ArmorStuff stuff, Dye? tint)
    {
        var (c, grain, pattern) = PadCloth(stuff, tint);
        var trim = PadTrim(stuff, tint);
        b.On(Bone.Body, Vector3.Zero);
        Shell(b, f, g, 0.9f, c, grain, pattern);
        float wide = f.Hip + g, deep = f.HipDeep + g;
        b.Mid(wide, 0.772f, 0.936f, -deep, deep, c, grain, pattern); // vom Hosenbund bis an die Schenkelpolster
        b.Mid(wide + 0.004f, 0.768f, 0.794f, -(deep + 0.004f), deep + 0.004f, trim, grain, pattern); // Saum
        b.Mid(f.Neck + 0.028f, 1.442f, 1.47f + g * 0.6f, -(f.Neck + 0.016f), f.Neck + 0.032f, trim, grain, pattern); // Kragen
        if (stuff == ArmorStuff.Fur)
        {
            Front(b, f, g, -0.01f, 0.01f, 0.82f, 1.43f, 0.003f, Leather, 0.4f);
            foreach (float y in new[] { 1.02f, 1.16f, 1.3f }) Front(b, f, g, -0.036f, 0.036f, y, y + 0.016f, 0.007f, Horn, 0);
            return;
        }
        foreach (float x in new[] { -0.168f, -0.088f, -0.008f, 0.072f, 0.152f })
        {
            float at = x * f.Chest / 0.27f;
            Front(b, f, g, at, at + 0.01f, 0.82f, 1.43f, 0.0025f, trim, 0);
            Back(b, f, g, at, at + 0.01f, 0.82f, 1.43f, 0.0025f, trim, 0);
        }
        if (stuff != ArmorStuff.Tailored) return;
        // geschneidert: Quernähte ringsum und vorn eine Reihe Knebel
        foreach (float y in new[] { 0.99f, 1.12f, 1.25f, 1.38f })
        {
            Front(b, f, g, -f.Chest * 0.8f, f.Chest * 0.8f, y, y + 0.007f, 0.0025f, trim, 0);
            Back(b, f, g, -f.Chest * 0.8f, f.Chest * 0.8f, y, y + 0.007f, 0.0025f, trim, 0);
        }
        foreach (float y in new[] { 0.94f, 1.06f, 1.18f, 1.3f, 1.41f }) Front(b, f, g, -0.03f, 0.03f, y, y + 0.014f, 0.008f, Horn, 0);
    }

    /// <summary>
    /// Kettenhemd bis auf die Schenkel (<paramref name="shortHem"/>: nur bis unter die Hüften), der Saum je nach Metall (Lederkante,
    /// helle Borte, Zacken, dunkle Borte); ohne Platte (<paramref name="open"/>) mit Ledergürtel.
    /// </summary>
    private static void MailShirt(Builder b, Frame f, float g, ToolMaterial metal, bool open, bool shortHem)
    {
        float up = shortHem ? 0.134f : 0; // um so viel rückt der Saum hoch
        var c = MetalColor(metal);
        var hem = metal.Style switch { ToolStyle.Hammered => Leather, ToolStyle.Cast => c.Lightened(0.28f), _ => c.Darkened(0.32f) };
        Shell(b, f, g, 0.9f, c, 0.5f, FigurePattern.Rings);
        b.Mid(f.Hip + g, 0.726f, 0.936f, -(f.HipDeep + g), f.HipDeep + g, c, 0.5f, FigurePattern.Rings);
        for (int side = -1; side <= 1; side += 2)
        {
            OnSkirt(b, f, side);
            float step = side > 0 ? 0.002f : 0, deep = f.HipDeep + g + 0.006f + step;
            b.Side(side, -0.006f, f.Hip + g + 0.008f, 0.556f + up - step, 0.79f - step, -deep, deep, c, 0.5f, FigurePattern.Rings);
            if (metal.Style != ToolStyle.Forged)
            {
                b.Side(side, -0.008f, f.Hip + g + 0.012f, 0.55f + up - step, 0.576f + up - step, -(deep + 0.004f), deep + 0.004f, hem, 0.6f);
                continue;
            }
            for (float x = 0.006f; x + 0.028f < f.Hip + g; x += 0.052f)
            {
                b.Side(side, x, x + 0.028f, 0.524f + up - step, 0.56f + up - step, -(deep + 0.003f), -(deep - 0.016f), c, 0.5f, FigurePattern.Rings);
                b.Side(side, x, x + 0.028f, 0.524f + up - step, 0.56f + up - step, deep - 0.016f, deep + 0.003f, c, 0.5f, FigurePattern.Rings);
            }
        }
        b.On(Bone.Body, Vector3.Zero);
        b.Mid(f.Neck + 0.024f, 1.45f, 1.466f + g, -(f.Neck + 0.012f), f.Neck + 0.03f, Leather, 0.6f);
        if (!open) return;
        float belt = f.HipDeep + g + 0.008f;
        b.Mid(f.Hip + g + 0.006f, 0.866f, 0.928f, -belt, belt, Leather, 0.6f);
        b.Mid(0.036f, 0.861f, 0.933f, -(belt + 0.01f), -belt + 0.006f, c.Lightened(0.22f), 0.2f);
        Front(b, f, g, -f.Neck * 0.45f, f.Neck * 0.45f, 1.376f, 1.43f + g * 0.6f, 0.004f, c.Darkened(0.3f));
    }

    /// <summary>Kupfer: getriebene Brust- und Rückenscheibe an Lederriemen.</summary>
    private static void BreastDisc(Builder b, Frame f, float g, Color c)
    {
        var dark = c.Darkened(0.24f);
        var light = c.Lightened(0.2f);
        const float cy = 1.196f;
        float r = f.Chest * 0.66f, front = f.ChestDeep + g, yoke = f.ChestDeep - 0.012f + g, s0 = f.Chest * 0.36f, s1 = s0 + 0.038f;
        Front(b, f, g, s0, s1, cy + r * 0.6f, 1.452f + g, 0.008f, Leather, 0.6f);
        Front(b, f, g, -s1, -s0, cy + r * 0.6f, 1.452f + g, 0.008f, Leather, 0.6f);
        b.Both(s0, s1, 1.43f, 1.456f + g, -(yoke + 0.004f), yoke + 0.004f, Leather, 0.6f);
        b.Both(s0, s1, cy - 0.03f, 1.449f + g, yoke - 0.008f, front + 0.009f, Leather, 0.6f);
        b.Mid(f.Chest + g + 0.007f, cy - 0.028f, cy + 0.016f, -(front + 0.007f), front + 0.007f, Leather, 0.6f);
        // die Scheibe, in Stufen gewölbt
        b.Mid(r, cy - r * 0.52f, cy + r * 0.52f, -(front + 0.022f), -front + 0.004f, dark, 0.9f);
        b.Mid(r * 0.82f, cy - r * 0.82f, cy + r * 0.82f, -(front + 0.027f), -front + 0.004f, c, 0.9f);
        b.Mid(r * 0.52f, cy - r, cy + r, -(front + 0.019f), -front + 0.004f, dark, 0.9f);
        b.Mid(r * 0.48f, cy - r * 0.48f, cy + r * 0.48f, -(front + 0.038f), -front, light, 0.9f);
        b.Mid(r * 0.2f, cy - r * 0.2f, cy + r * 0.2f, -(front + 0.054f), -front, c, 0.6f);
        float k = r * 0.66f;
        foreach (var (x, y) in new[] { (-k, 0f), (k, 0f), (0f, k), (0f, -k) })
            b.Box(x - 0.01f, x + 0.01f, cy + y - 0.01f, cy + y + 0.01f, -(front + 0.036f), -front, light.Lightened(0.2f), 0);
        float r2 = r * 0.72f;
        b.Mid(r2, cy - r2 * 0.58f, cy + r2 * 0.58f, front - 0.004f, front + 0.022f, dark, 0.9f);
        b.Mid(r2 * 0.62f, cy - r2, cy + r2, front - 0.004f, front + 0.018f, c, 0.9f);
    }

    /// <summary>Bronze: Muskelpanzer, darunter Lederstreifen mit Bronzeenden.</summary>
    private static void MuscleCuirass(Builder b, Frame f, float g, Color c)
    {
        var light = c.Lightened(0.18f);
        var dark = c.Darkened(0.24f);
        float front = f.ChestDeep + g, belly = f.WaistDeep + g, yoke = f.ChestDeep - 0.012f + g;
        Shell(b, f, g, 0.9f, c, 0.25f);
        b.Mid(f.Hip + g, 0.858f, 0.94f, -(f.HipDeep + g), f.HipDeep + g, dark, 0.25f);
        b.Mid(f.Hip + g + 0.01f, 0.855f, 0.878f, -(f.HipDeep + g + 0.01f), f.HipDeep + g + 0.01f, light, 0.25f);
        b.Both(0.006f, f.Chest * 0.82f, 1.214f, 1.346f, -(front + 0.017f), -front + 0.004f, light, 0.25f); // Brustmuskeln
        b.Both(0.012f, f.Chest * 0.76f, 1.194f, 1.216f, -(front + 0.009f), -front + 0.004f, dark, 0.25f);
        float ab = f.Waist * 0.3f;
        for (int i = 0; i < 3; i++) // Bauchmuskeln
        {
            float y = 0.928f + i * 0.076f;
            b.Both(0.008f, 0.008f + ab, y, y + 0.062f, -(belly + 0.015f - i * 0.001f), -belly + 0.004f, light, 0.25f);
        }
        Front(b, f, g, -0.006f, 0.006f, 0.93f, 1.36f, 0.021f, dark, 0.25f);
        Front(b, f, g, -(f.Neck + 0.045f), f.Neck + 0.045f, 1.398f, 1.428f + g * 0.6f, 0.006f, light, 0.25f);
        b.Both(f.Yoke * 0.44f, f.Yoke * 0.74f, 1.37f, 1.458f + g, -(yoke + 0.017f), yoke + 0.017f, dark, 0.25f);
        b.Both(f.Yoke * 0.53f, f.Yoke * 0.65f, 1.378f, 1.404f, -(yoke + 0.028f), -yoke, light, 0);

        // Lederstreifen über den Hüften, sie gehen mit den Beinen
        for (int side = -1; side <= 1; side += 2)
        {
            OnSkirt(b, f, side);
            float lift = side > 0 ? 0.002f : 0;
            int i = 0;
            for (float x = -0.004f; x < f.Hip + g - 0.03f; x += 0.05f, i++)
            {
                float deep = f.HipDeep + g + 0.005f + lift + i % 2 * 0.003f;
                foreach (int way in new[] { -1, 1 })
                {
                    float near = way * (deep - 0.02f), far = way * deep, tipFar = way * (deep + 0.005f);
                    b.Side(side, x, x + 0.042f, 0.6f - lift, 0.872f - lift, MathF.Min(near, far), MathF.Max(near, far), Strap, 0.6f);
                    b.Side(side, x - 0.001f, x + 0.043f, 0.597f - lift, 0.632f - lift, MathF.Min(near + way * 0.006f, tipFar),
                        MathF.Max(near + way * 0.006f, tipFar), c, 0.25f);
                }
            }
            int k = 0;
            for (float z = -(f.HipDeep + g) + 0.006f; z + 0.042f <= f.HipDeep + g; z += 0.05f, k++)
            {
                float outer = f.Hip + g + 0.008f + k % 2 * 0.003f + lift;
                b.Side(side, f.Hip + g - 0.014f, outer, 0.601f, 0.869f, z, z + 0.042f, Strap, 0.6f);
                b.Side(side, f.Hip + g - 0.012f, outer + 0.004f, 0.599f, 0.634f, z - 0.001f, z + 0.043f, c, 0.25f);
            }
        }
    }

    /// <summary>Eisen: Brust- und Rückenplatte aus genieteten Spangen, unten schaut die Kette vor.</summary>
    private static void BandedCuirass(Builder b, Frame f, float g, Color c)
    {
        var dark = c.Darkened(0.32f);
        var light = c.Lightened(0.2f);
        var rivet = c.Lightened(0.42f);
        float front = f.ChestDeep + g, waist = f.WaistDeep + g, yoke = f.ChestDeep - 0.012f + g;
        Shell(b, f, g, 0.955f, c, 0.5f);
        b.Mid(f.Waist + g + 0.006f, 0.95f, 0.99f, -(waist + 0.006f), waist + 0.006f, dark, 0.3f); // Bauchband
        b.Mid(f.Chest + g + 0.006f, 1.19f, 1.226f, -(front + 0.006f), front + 0.006f, dark, 0.3f); // Brustband
        Front(b, f, g, -0.022f, 0.022f, 0.99f, 1.44f, 0.01f, light, 0.3f); // Spangen vorn und hinten
        Back(b, f, g, -0.022f, 0.022f, 0.99f, 1.44f, 0.01f, light, 0.3f);
        foreach (float x in new[] { 0.07f, f.Chest * 0.72f })
        {
            b.Both(x, x + 0.022f, 1.197f, 1.219f, -(front + 0.014f), -front, rivet, 0);
            b.Both(x, x + 0.022f, 0.959f, 0.981f, -(waist + 0.014f), -waist, rivet, 0);
        }
        b.Both(f.Yoke * 0.46f, f.Yoke * 0.72f, 1.37f, 1.456f + g, -(yoke + 0.008f), yoke + 0.008f, dark, 0.3f); // Schulterspangen
        b.Both(f.Yoke * 0.55f, f.Yoke * 0.63f, 1.385f, 1.407f, -(yoke + 0.017f), -yoke, rivet, 0);
        b.Mid(f.Neck + 0.04f, 1.436f, 1.47f + g * 0.4f, -(f.Neck + 0.03f), f.Neck + 0.036f, dark, 0.3f);
    }

    /// <summary>Stahl: Brustplatte mit Grat, geschobene Bauchreifen und Beintaschen.</summary>
    private static void PlateCuirass(Builder b, Frame f, float g, Color c)
    {
        var light = c.Lightened(0.22f);
        var dark = c.Darkened(0.4f);
        float front = f.ChestDeep + g, hip = f.HipDeep + g;
        Shell(b, f, g, 0.9f, c, 0.12f);
        b.Both(0.012f, f.Chest * 0.9f, 1.168f, 1.346f, -(front + 0.013f), -front + 0.004f, c.Lightened(0.07f), 0.12f);
        b.Mid(f.Chest * 0.62f, 1.138f, 1.172f, -(front + 0.007f), -front + 0.004f, dark, 0.12f); // Unterkante der Brustplatte
        Front(b, f, g, -0.011f, 0.011f, 1.14f, 1.38f, 0.022f, light, 0.12f);
        b.Both(f.Chest * 0.72f, f.Chest * 0.72f + 0.018f, 1.318f, 1.336f, -(front + 0.02f), -front, light, 0);
        for (int i = 0; i < 3; i++) // Bauchreifen
        {
            float y = 0.91f + i * 0.066f, grow = g + 0.016f - i * 0.004f;
            b.Mid(f.Waist + grow, y, y + 0.054f, -(f.WaistDeep + grow), f.WaistDeep + grow, i % 2 == 0 ? c : light, 0.12f);
            b.Mid(f.Waist + grow + 0.002f, y - 0.003f, y + 0.009f, -(f.WaistDeep + grow + 0.002f), f.WaistDeep + grow + 0.002f, dark, 0.12f);
        }
        b.Mid(f.Hip + g + 0.006f, 0.792f, 0.94f, -(hip + 0.006f), hip + 0.006f, c, 0.12f);
        b.Mid(f.Hip + g + 0.012f, 0.79f, 0.822f, -(hip + 0.012f), hip + 0.012f, dark, 0.12f);
        b.Mid(f.Hip + g + 0.014f, 0.884f, 0.906f, -(hip + 0.014f), hip + 0.014f, Leather, 0.6f);
        b.Mid(f.Neck + 0.052f, 1.43f + g * 0.3f, 1.478f + g * 0.3f, -(f.Neck + 0.036f), f.Neck + 0.044f, dark, 0.12f); // Kragen

        for (int side = -1; side <= 1; side += 2) // Beintaschen
        {
            OnSkirt(b, f, side);
            float step = side > 0 ? 0.002f : 0;
            b.Side(side, 0.006f, f.Hip + g + 0.017f, 0.692f - step, 0.846f - step, -(hip + 0.022f + step), -(hip - 0.006f), c, 0.12f);
            b.Side(side, 0.012f, f.Hip + g + 0.012f, 0.588f - step, 0.706f - step, -(hip + 0.03f + step), -(hip + 0.002f), c.Lightened(0.06f), 0.12f);
            b.Side(side, 0.01f, f.Hip + g + 0.014f, 0.584f - step, 0.608f - step, -(hip + 0.034f + step), -(hip + 0.01f), dark, 0.12f);
            b.Side(side, f.Hip * 0.45f, f.Hip * 0.45f + 0.018f, 0.794f, 0.812f, -(hip + 0.03f), -hip, light, 0);
            b.Side(side, f.Hip + g - 0.012f, f.Hip + g + 0.023f, 0.7f - step, 0.842f - step, -(hip - 0.012f), hip - 0.012f, c, 0.12f);
            b.Side(side, -0.006f, f.Hip + g + 0.004f, 0.736f - step, 0.834f - step, hip - 0.006f, hip + 0.016f + step, c, 0.12f);
        }
    }

    // ---------------- Schultern und Arme (im Rahmen der Schulter) ----------------

    private static void ArmArmor(Builder b, Frame f, Outfit o, int side)
    {
        float a = f.Arm, s = ArmThick(o);
        var shoulder = o.Armor[ArmorSpot.Shoulders];
        var upper = o.Armor[ArmorSpot.UpperArms];
        var fore = o.Armor[ArmorSpot.Forearms];
        OnArm(b, side);

        if (shoulder.ShownPadding is { } sp)
        {
            var (c, grain, pattern) = PadCloth(sp, shoulder.Tint);
            float h = a + 0.005f + s + PadOver;
            b.Mid(h, -0.096f, 0.073f, -(h - 0.004f), h - 0.004f, c, grain, pattern);
            b.Mid(h + 0.004f, -0.1f, -0.076f, -h, h, PadTrim(sp, shoulder.Tint), grain, pattern);
        }
        if (shoulder.Chain is { } sc)
        {
            float h = a + 0.005f + s + ChainOver;
            b.Mid(h, -0.11f, 0.079f, -(h - 0.004f), h - 0.004f, MetalColor(sc), 0.5f, FigurePattern.Rings);
        }
        if (shoulder.IsLate) LateShoulder(b, a + s, side, shoulder.Hide);
        else if (shoulder.IsLeather)
        {
            int at = b.List.Count;
            ShoulderLeather(b, a + s, side);
            if (shoulder.IsPelt) Furry(b, at, shoulder.Hide, true);
        }
        else if (shoulder.Outer is { } sm)
        {
            if (shoulder.Form == ArmorForm.Plate) ShoulderPlate(b, a + s, side, sm);
            else ShoulderForm(b, a + s, side, shoulder.Form, sm);
        }

        if (upper.ShownPadding is { } up)
        {
            var (c, grain, pattern) = PadCloth(up, upper.Tint);
            float h = a + s + PadOver;
            b.Mid(h, -0.305f, -0.015f, -(h - 0.004f), h - 0.004f, c, grain, pattern);
            foreach (float y in new[] { -0.222f, -0.13f }) b.Mid(h + 0.003f, y, y + 0.014f, -(h - 0.001f), h - 0.001f, PadTrim(up, upper.Tint), grain, pattern);
        }
        if (upper.Chain is { } uc)
        {
            float h = a + s + ChainOver;
            b.Mid(h, -0.318f, -0.01f, -(h - 0.004f), h - 0.004f, MetalColor(uc), 0.5f, FigurePattern.Rings);
        }
        if (upper.IsLate) LateSleeve(b, a + s + PlateOver, side, upper.Hide, false);
        else if (upper.IsLeather)
        {
            int at = b.List.Count;
            UpperArmLeather(b, a + s + PlateOver, side);
            if (upper.IsPelt) Furry(b, at, upper.Hide, true);
        }
        else if (upper.Outer is { } um)
        {
            if (upper.Form == ArmorForm.Plate) UpperArmPlate(b, a + s + PlateOver, side, um);
            else UpperArmForm(b, a + s + PlateOver, side, upper.Form, um);
        }

        if (fore.ShownPadding is { } fp)
        {
            var (c, grain, pattern) = PadCloth(fp, fore.Tint);
            float h = a - 0.005f + s + PadOver;
            b.Mid(h, -0.488f, -0.283f, -(h + 0.002f), h - 0.008f, c, grain, pattern);
            b.Mid(h + 0.004f, -0.492f, -0.466f, -(h + 0.006f), h - 0.004f, PadTrim(fp, fore.Tint), grain, pattern);
            b.Mid(h + 0.003f, -0.39f, -0.376f, -(h + 0.005f), h - 0.005f, PadTrim(fp, fore.Tint), grain, pattern);
        }
        if (fore.Chain is { } fc)
        {
            float h = a - 0.005f + s + ChainOver;
            b.Mid(h, -0.496f, -0.278f, -(h + 0.006f), h - 0.008f, MetalColor(fc), 0.5f, FigurePattern.Rings);
            if (!fore.HasOuter) b.Mid(h + 0.004f, -0.49f, -0.462f, -(h + 0.006f), h - 0.004f, Leather, 0.6f);
        }
        if (fore.IsLate) LateSleeve(b, a - 0.005f + s + PlateOver, side, fore.Hide, true);
        else if (fore.IsLeather)
        {
            int at = b.List.Count;
            ForearmLeather(b, a - 0.005f + s + PlateOver, side);
            if (fore.IsPelt) Furry(b, at, fore.Hide, true);
        }
        else if (fore.Outer is { } fm)
        {
            if (fore.Form == ArmorForm.Plate) ForearmPlate(b, f, a - 0.005f + s + PlateOver, s, side, fm);
            else ForearmForm(b, a - 0.005f + s + PlateOver, side, fore.Form, fm);
        }
    }

    /// <summary><paramref name="r"/> ist die Armbreite mit Kleidung.</summary>
    private static void ShoulderPlate(Builder b, float r, int side, ToolMaterial metal)
    {
        var c = PlateColor(metal);
        var light = c.Lightened(0.2f);
        var dark = c.Darkened(0.3f);
        switch (metal.Style)
        {
            case ToolStyle.Hammered: // eine getriebene Schale mit Nieten, am Riemen
                b.Mid(r + 0.034f, -0.05f, 0.092f, -(r + 0.028f), r + 0.028f, c, 0.9f);
                b.Mid(r + 0.038f, -0.064f, -0.042f, -(r + 0.032f), r + 0.032f, dark, 0.6f);
                foreach (float z in new[] { -0.042f, 0.02f })
                    b.Side(side, r + 0.03f, r + 0.047f, -0.012f, 0.012f, z, z + 0.022f, c.Lightened(0.35f), 0);
                b.Mid(r + 0.03f, -0.112f, -0.09f, -(r + 0.024f), r + 0.024f, Leather, 0.6f);
                break;
            case ToolStyle.Cast: // Schulterklappen mit Lederstreifen
            {
                float arm = r + 0.012f;
                b.Mid(arm + 0.018f, -0.012f, 0.09f, -(arm + 0.012f), arm + 0.012f, c, 0.25f);
                b.Mid(arm + 0.023f, -0.018f, 0.006f, -(arm + 0.017f), arm + 0.017f, c.Lightened(0.18f), 0.25f);
                float step = arm * 2 / 4;
                for (int i = 0; i < 4; i++) // außen, vorn und hinten
                {
                    float z = -arm + i * step;
                    b.Side(side, arm - 0.008f, arm + 0.013f, -0.132f, -0.014f, z + 0.003f, z + step - 0.003f, Strap, 0.6f);
                    float x = -arm + i * step;
                    b.Box(x + 0.003f, x + step - 0.003f, -0.12f, -0.015f, -(arm + 0.011f), -(arm - 0.012f), Strap, 0.6f);
                    b.Box(x + 0.003f, x + step - 0.003f, -0.12f, -0.015f, arm - 0.012f, arm + 0.011f, Strap, 0.6f);
                }
                break;
            }
            case ToolStyle.Forged: // übereinander genietete Spangen
                b.Mid(r + 0.036f, -0.004f, 0.092f, -(r + 0.029f), r + 0.029f, c, 0.5f);
                b.Mid(r + 0.031f, -0.058f, 0.002f, -(r + 0.026f), r + 0.026f, c.Darkened(0.07f), 0.5f);
                b.Mid(r + 0.028f, -0.108f, -0.052f, -(r + 0.023f), r + 0.023f, c, 0.5f);
                b.Mid(r + 0.039f, -0.008f, 0.012f, -(r + 0.032f), r + 0.032f, dark, 0.3f);
                b.Mid(r + 0.034f, -0.062f, -0.046f, -(r + 0.029f), r + 0.029f, dark, 0.3f);
                foreach (float z in new[] { -0.04f, 0.018f })
                    b.Side(side, r + 0.032f, r + 0.047f, 0.04f, 0.062f, z, z + 0.022f, c.Lightened(0.42f), 0);
                break;
            default: // geschichtete Schulterkacheln
                b.Mid(r + 0.046f, -0.016f, 0.094f, -(r + 0.034f), r + 0.034f, c, 0.12f);
                b.Mid(r + 0.037f, -0.07f, -0.008f, -(r + 0.028f), r + 0.028f, light, 0.12f);
                b.Mid(r + 0.028f, -0.126f, -0.062f, -(r + 0.022f), r + 0.022f, c, 0.12f);
                b.Mid(r + 0.022f, 0.088f, 0.11f, -(r + 0.014f), r + 0.014f, light, 0.12f);
                b.Mid(r + 0.048f, -0.019f, -0.005f, -(r + 0.036f), r + 0.036f, c.Darkened(0.4f), 0.12f); // Fugen
                b.Mid(r + 0.039f, -0.073f, -0.061f, -(r + 0.03f), r + 0.03f, c.Darkened(0.4f), 0.12f);
                b.Side(side, r + 0.042f, r + 0.056f, 0.028f, 0.05f, -0.012f, 0.01f, c.Darkened(0.4f), 0.12f);
                break;
        }
    }

    /// <summary><paramref name="r"/> ist die halbe Breite der Platte um den Oberarm.</summary>
    private static void UpperArmPlate(Builder b, float r, int side, ToolMaterial metal)
    {
        var c = PlateColor(metal);
        var light = c.Lightened(0.2f);
        switch (metal.Style)
        {
            case ToolStyle.Hammered: // außen eine einzelne Platte, darüber der Armreif
                b.Side(side, r - 0.02f, r + 0.012f, -0.262f, -0.05f, -(r - 0.02f), r - 0.02f, c, 0.9f);
                b.Mid(r + 0.004f, -0.212f, -0.166f, -(r + 0.003f), r + 0.003f, c.Darkened(0.12f), 0.9f);
                b.Mid(r + 0.007f, -0.196f, -0.182f, -(r + 0.006f), r + 0.006f, c.Lightened(0.32f), 0.5f);
                break;
            case ToolStyle.Cast:
                b.Mid(r + 0.003f, -0.262f, -0.06f, -(r + 0.002f), r - 0.002f, c, 0.25f);
                b.Mid(r + 0.008f, -0.268f, -0.244f, -(r + 0.007f), r + 0.003f, light, 0.25f);
                b.Mid(r + 0.008f, -0.084f, -0.062f, -(r + 0.007f), r + 0.003f, light, 0.25f);
                break;
            case ToolStyle.Forged:
                b.Mid(r + 0.002f, -0.274f, -0.04f, -(r + 0.001f), r + 0.001f, c, 0.5f);
                foreach (float y in new[] { -0.258f, -0.168f, -0.076f })
                {
                    b.Mid(r + 0.007f, y, y + 0.02f, -(r + 0.006f), r + 0.006f, c.Darkened(0.32f), 0.3f);
                    b.Side(side, r, r + 0.015f, y + 0.002f, y + 0.018f, -0.01f, 0.01f, c.Lightened(0.42f), 0);
                }
                break;
            default:
                b.Mid(r + 0.004f, -0.29f, -0.03f, -(r + 0.002f), r + 0.002f, c, 0.12f);
                b.Mid(r + 0.009f, -0.046f, -0.026f, -(r + 0.007f), r + 0.007f, light, 0.12f);
                b.Mid(r + 0.007f, -0.17f, -0.158f, -(r + 0.005f), r + 0.005f, c.Darkened(0.4f), 0.12f);
                break;
        }
    }

    /// <summary><paramref name="r"/> ist die halbe Breite der Platte um den Unterarm, <paramref name="sleeve"/> die Dicke des Ärmels.</summary>
    private static void ForearmPlate(Builder b, Frame f, float r, float sleeve, int side, ToolMaterial metal)
    {
        const float wrist = -0.48f;
        var c = PlateColor(metal);
        var light = c.Lightened(0.2f);
        switch (metal.Style)
        {
            case ToolStyle.Hammered:
                b.Mid(r + 0.006f, wrist, wrist + 0.11f, -(r + 0.009f), r - 0.004f, c, 0.9f);
                b.Mid(r + 0.01f, wrist + 0.046f, wrist + 0.064f, -(r + 0.013f), r, c.Lightened(0.32f), 0.5f);
                break;
            case ToolStyle.Cast: // Armschiene
                b.Mid(r + 0.004f, wrist, wrist + 0.15f, -(r + 0.007f), r - 0.004f, c, 0.25f);
                b.Mid(r + 0.009f, wrist - 0.004f, wrist + 0.018f, -(r + 0.012f), r + 0.001f, light, 0.25f);
                b.Mid(r + 0.008f, wrist + 0.132f, wrist + 0.156f, -(r + 0.011f), r, light, 0.25f);
                break;
            case ToolStyle.Forged: // Eisenbänder, mit Riemen geschnürt
                b.Mid(r + 0.002f, wrist, wrist + 0.176f, -(r + 0.004f), r - 0.004f, c, 0.5f);
                b.Side(side, r - 0.002f, r + 0.012f, wrist + 0.005f, wrist + 0.17f, -0.015f, 0.015f, light, 0.3f);
                b.Box(-0.014f, 0.014f, wrist + 0.007f, wrist + 0.168f, -(r + 0.014f), -r, light, 0.3f);
                foreach (float y in new[] { wrist + 0.014f, wrist + 0.136f })
                    b.Mid(r + 0.008f, y, y + 0.022f, -(r + 0.017f), r + 0.002f, Leather, 0.6f);
                break;
            default: // Ellenbogenkachel, Armzeug und Panzerhandschuh mit ausgestellter Stulpe
            {
                float a = f.Arm;
                b.Mid(r + 0.012f, -0.35f, -0.262f, -(r + 0.012f), r + 0.01f, light, 0.12f);
                b.Side(side, r + 0.008f, r + 0.032f, -0.338f, -0.276f, -0.03f, 0.03f, c, 0.12f);
                b.Mid(r + 0.003f, -0.5f, -0.336f, -(r + 0.006f), r - 0.004f, c, 0.12f);
                float cuff = MathF.Max(a - 0.004f, a - 0.02f + sleeve);
                b.Mid(cuff, -0.612f, -0.494f, -(a + 0.018f), a - 0.022f, c, 0.12f);
                b.Mid(cuff + 0.004f, -0.53f, -0.506f, -(a + 0.022f), a - 0.018f, light, 0.12f);
                Fist(b, f, side, c.Darkened(0.08f), 0.007f, 0.12f);
                b.Mid(f.Hand + 0.012f, -0.698f, -0.674f, -0.108f, -0.08f, light, 0.12f);
                break;
            }
        }
    }

    // ---------------- Beine ----------------

    private static void LegArmor(Builder b, Frame f, Outfit o)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            ThighArmor(b, f, o, side);
            KneeArmor(b, f, o, side);
            ShinArmor(b, f, o, side);
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Eine schmale Leiste vorn auf dem Bein, <paramref name="front"/> vor der Beinmitte.</summary>
    private static void Ridge(Builder b, Frame f, int side, float half, float y0, float y1, float front, float deep, Color color)
    {
        float x = side * f.HipX;
        b.Box(x - half, x + half, y0, y1, -front, -front + deep, color, 0.25f);
    }

    /// <summary>
    /// Der Pelzmantel hängt als Rock über den Schenkeln (vorn bis 0,175, seitlich bis 0,155 vom Bein aus). Die äußere Rüstung
    /// liegt in jedem Fall davor und nicht in einer Ebene mit ihm.
    /// </summary>
    private static float CoatLift(Outfit o) => MathF.Max(o.Coat == ItemIds.FurCoat ? 0.04f : 0, HemLift(o));

    private static void ThighArmor(Builder b, Frame f, Outfit o, int side)
    {
        var spot = o.Armor[ArmorSpot.Thighs];
        float w = f.Thigh, d = f.ThighDeep, l = LegThick(o.Trousers);
        OnThigh(b, f, side);
        if (spot.ShownPadding is { } stuff)
        {
            var (c, grain, pattern) = PadCloth(stuff, spot.Tint);
            float g = l + PadOver + 0.003f; // die Schenkel sind flacher als die Hüfte: sonst stünde der Hosenboden davor
            Limb(b, f, side, w + g, 0.385f, 0.776f, -(d + g), d + g, c, grain, pattern);
            foreach (float y in new[] { 0.485f, 0.6f, 0.715f })
                Limb(b, f, side, w + g + 0.003f, y, y + 0.012f, -(d + g + 0.003f), d + g + 0.003f, PadTrim(stuff, spot.Tint), grain, pattern);
        }
        if (spot.Chain is { } chain)
        {
            float g = l + ChainOver;
            Limb(b, f, side, w + g, 0.368f, 0.782f, -(d + g), d + g, MetalColor(chain), 0.5f, FigurePattern.Rings);
        }
        if (spot.IsLate)
        {
            LateThigh(b, f, side, l + PlateOver + CoatLift(o), spot.Hide);
            return;
        }
        if (spot.IsLeather)
        {
            int at = b.List.Count;
            ThighLeather(b, f, side, l + PlateOver + CoatLift(o));
            if (spot.IsPelt) Furry(b, at, spot.Hide, true);
            return;
        }
        if (spot.Outer is not { } metal) return;
        if (spot.Form != ArmorForm.Plate)
        {
            ThighForm(b, f, side, l + PlateOver + CoatLift(o), spot.Form, metal);
            return;
        }
        var p = PlateColor(metal);
        var light = p.Lightened(0.2f);
        var dark = p.Darkened(0.24f);
        float t = l + PlateOver + CoatLift(o);
        switch (metal.Style)
        {
            case ToolStyle.Hammered: // eine einzelne Platte an zwei Riemen
                Limb(b, f, side, w * 0.72f, 0.47f, 0.7f, -(d + t + 0.012f), -(d + t - 0.02f), p, 0.9f);
                Limb(b, f, side, w * 0.46f, 0.5f, 0.672f, -(d + t + 0.021f), -(d + t), light, 0.9f);
                foreach (float y in new[] { 0.502f, 0.644f })
                    Limb(b, f, side, w + t + 0.003f, y, y + 0.026f, -(d + t + 0.003f), d + t + 0.003f, Leather, 0.6f);
                Ridge(b, f, side, 0.01f, 0.678f, 0.698f, d + t + 0.019f, 0.02f, light.Lightened(0.2f));
                Ridge(b, f, side, 0.01f, 0.474f, 0.494f, d + t + 0.019f, 0.02f, light.Lightened(0.2f));
                break;
            case ToolStyle.Cast: // gegossene Schale vorn, hinten gebunden
                Limb(b, f, side, w + t, 0.45f, 0.74f, -(d + t + 0.004f), d * 0.2f, p, 0.25f);
                foreach (float y in new[] { 0.447f, 0.722f })
                    Limb(b, f, side, w + t + 0.005f, y, y + 0.022f, -(d + t + 0.009f), d * 0.2f + 0.004f, light, 0.25f);
                foreach (float y in new[] { 0.5f, 0.665f })
                    Limb(b, f, side, w + t - 0.002f, y, y + 0.024f, 0, d + t - 0.001f, Leather, 0.6f);
                Ridge(b, f, side, 0.012f, 0.47f, 0.72f, d + t + 0.012f, 0.018f, light);
                break;
            case ToolStyle.Forged: // Eisenschienen zwischen zwei Bändern
                Limb(b, f, side, w + t, 0.45f, 0.75f, -(d + t), d * 0.3f, p, 0.5f);
                foreach (float x in new[] { -0.6f, 0f, 0.6f })
                {
                    float at = side * f.HipX + x * w;
                    b.Box(at - 0.011f, at + 0.011f, 0.455f, 0.745f, -(d + t + 0.009f), -(d + t - 0.01f), light, 0.3f);
                }
                foreach (float y in new[] { 0.462f, 0.712f })
                    Limb(b, f, side, w + t + 0.005f, y, y + 0.024f, -(d + t + 0.013f), d + t + 0.002f, Leather, 0.6f);
                break;
            default: // Diechling
                Limb(b, f, side, w + t, 0.4f, 0.772f, -(d + t), d + t, p, 0.12f);
                Limb(b, f, side, w + t + 0.005f, 0.398f, 0.424f, -(d + t + 0.005f), d + t + 0.005f, dark, 0.12f);
                Ridge(b, f, side, 0.011f, 0.43f, 0.74f, d + t + 0.011f, 0.018f, light);
                break;
        }
    }

    private static void KneeArmor(Builder b, Frame f, Outfit o, int side)
    {
        var spot = o.Armor[ArmorSpot.Knees];
        float w = f.Thigh, d = f.ThighDeep, sw = w - 0.011f, sd = d - 0.012f, l = LegThick(o.Trousers);

        // Polster und Kette umschließen das Gelenk mit je einem Stück am Ober- und Unterschenkel
        void Joint(float g, Color color, float grain, FigurePattern pattern)
        {
            OnThigh(b, f, side);
            Limb(b, f, side, w + g, 0.374f, 0.452f, -(d + g), d + g, color, grain, pattern);
            OnShin(b, f, side);
            Limb(b, f, side, sw + g + 0.004f, 0.348f, 0.442f, -(sd + g + 0.004f), sd + g + 0.004f, color, grain, pattern);
        }

        if (spot.ShownPadding is { } stuff)
        {
            var (c, grain, pattern) = PadCloth(stuff, spot.Tint);
            Joint(l + PadOver + 0.005f, c, grain, pattern);
        }
        if (spot.Chain is { } chain) Joint(l + ChainOver + 0.003f, MetalColor(chain), 0.5f, FigurePattern.Rings);
        if (spot.IsLate)
        {
            LateKnee(b, f, side, l + PlateOver + CoatLift(o), spot.Hide);
            return;
        }
        if (spot.IsLeather)
        {
            int at = b.List.Count;
            KneeLeather(b, f, side, l + PlateOver + CoatLift(o));
            if (spot.IsPelt) Furry(b, at, spot.Hide, true);
            return;
        }
        if (spot.Outer is not { } metal) return;
        var p = PlateColor(metal);
        var light = p.Lightened(0.2f);
        var dark = p.Darkened(0.24f);
        float t = l + PlateOver + CoatLift(o);
        OnShin(b, f, side);
        if (spot.Form != ArmorForm.Plate)
        {
            KneeForm(b, f, side, t, spot.Form, metal);
            return;
        }
        switch (metal.Style)
        {
            case ToolStyle.Hammered:
                Limb(b, f, side, w * 0.62f, 0.358f, 0.446f, -(sd + t + 0.018f), -(sd + t - 0.016f), p, 0.9f);
                Limb(b, f, side, w * 0.42f, 0.338f, 0.466f, -(sd + t + 0.014f), -(sd + t - 0.016f), dark, 0.9f);
                Ridge(b, f, side, 0.02f, 0.382f, 0.422f, sd + t + 0.032f, 0.03f, light);
                Limb(b, f, side, sw + t + 0.008f, 0.386f, 0.412f, -(sd + t + 0.008f), sd + t + 0.008f, Leather, 0.6f);
                break;
            case ToolStyle.Cast:
                Limb(b, f, side, sw * 0.82f + t * 0.6f, 0.362f, 0.47f, -(sd + t + 0.021f), -(sd + t - 0.014f), light, 0.25f);
                Limb(b, f, side, sw * 0.46f, 0.386f, 0.494f, -(sd + t + 0.03f), -(sd + t - 0.004f), p, 0.25f);
                Limb(b, f, side, sw + t + 0.005f, 0.402f, 0.424f, -(sd + t + 0.005f), sd + t + 0.005f, Leather, 0.6f);
                break;
            case ToolStyle.Forged:
                Limb(b, f, side, sw * 0.86f + t * 0.8f, 0.352f, 0.464f, -(sd + t + 0.018f), -(sd + t - 0.016f), p, 0.5f);
                Limb(b, f, side, sw + t + 0.007f, 0.394f, 0.422f, -(sd + t + 0.023f), sd + t + 0.007f, dark, 0.3f);
                Ridge(b, f, side, 0.013f, 0.396f, 0.42f, sd + t + 0.031f, 0.012f, p.Lightened(0.42f));
                break;
            default: // Kniekachel mit Flügel
                Limb(b, f, side, sw + t + 0.014f, 0.356f, 0.458f, -(sd + t + 0.033f), sd * 0.2f, light, 0.12f);
                Limb(b, f, side, sw * 0.52f, 0.34f, 0.48f, -(sd + t + 0.042f), -sd, p, 0.12f);
                b.Side(side, f.HipX + sw + t + 0.008f, f.HipX + sw + t + 0.034f, 0.37f, 0.444f, -0.046f, 0.036f, p, 0.12f);
                break;
        }
    }

    private static void ShinArmor(Builder b, Frame f, Outfit o, int side)
    {
        var spot = o.Armor[ArmorSpot.Shins];
        float sw = f.Thigh - 0.011f, sd = f.ThighDeep - 0.012f;
        OnShin(b, f, side);
        if (spot.ShownPadding is { } stuff)
        {
            var (c, grain, pattern) = PadCloth(stuff, spot.Tint);
            float g = ShinOver(o, PadOver);
            Limb(b, f, side, sw + g, 0.094f, 0.392f, -(sd + g), sd + g, c, grain, pattern);
            foreach (float y in new[] { 0.13f, 0.23f, 0.33f })
                Limb(b, f, side, sw + g + 0.003f, y, y + 0.012f, -(sd + g + 0.003f), sd + g + 0.003f, PadTrim(stuff, spot.Tint), grain, pattern);
        }
        if (spot.Chain is { } chain)
        {
            float g = ShinOver(o, ChainOver);
            Limb(b, f, side, sw + g, 0.098f, 0.398f, -(sd + g), sd + g, MetalColor(chain), 0.5f, FigurePattern.Rings);
            if (!spot.HasOuter)
                foreach (float y in new[] { 0.11f, 0.316f })
                    Limb(b, f, side, sw + g + 0.006f, y, y + 0.028f, -(sd + g + 0.006f), sd + g + 0.006f, Leather, 0.6f);
        }
        if (spot.IsLate)
        {
            LateShin(b, f, side, ShinOver(o, PlateOver), spot.Hide);
            return;
        }
        if (spot.IsLeather)
        {
            int at = b.List.Count;
            ShinLeather(b, f, side, ShinOver(o, PlateOver));
            if (spot.IsPelt) Furry(b, at, spot.Hide, true);
            return;
        }
        if (spot.Outer is not { } metal) return;
        var p = PlateColor(metal);
        var light = p.Lightened(0.2f);
        var dark = p.Darkened(0.24f);
        float t = ShinOver(o, PlateOver);
        if (spot.Form != ArmorForm.Plate)
        {
            ShinForm(b, f, side, t, spot.Form, metal);
            return;
        }
        switch (metal.Style)
        {
            case ToolStyle.Hammered:
                Limb(b, f, side, sw * 0.66f, 0.13f, 0.33f, -(sd + t + 0.012f), -(sd + t - 0.02f), p, 0.9f);
                Limb(b, f, side, sw * 0.34f, 0.15f, 0.31f, -(sd + t + 0.02f), -sd, light, 0.9f);
                foreach (float y in new[] { 0.156f, 0.278f })
                    Limb(b, f, side, sw + t + 0.003f, y, y + 0.026f, -(sd + t + 0.003f), sd + t + 0.003f, Leather, 0.6f);
                break;
            case ToolStyle.Cast: // Beinschiene: vorn eine gegossene Schale, hinten gebunden
                Limb(b, f, side, sw + t, 0.094f, 0.372f, -(sd + t), sd * 0.35f, p, 0.25f);
                Limb(b, f, side, sw + t + 0.005f, 0.09f, 0.114f, -(sd + t + 0.005f), sd * 0.35f + 0.005f, dark, 0.25f);
                Ridge(b, f, side, 0.012f, 0.112f, 0.366f, sd + t + 0.011f, 0.018f, light);
                foreach (float y in new[] { 0.158f, 0.3f })
                    Limb(b, f, side, sw + t - 0.003f, y, y + 0.024f, 0, sd + t - 0.002f, Leather, 0.6f);
                break;
            case ToolStyle.Forged: // Eisenschienen mit Riemen
                Limb(b, f, side, sw + t, 0.1f, 0.372f, -(sd + t), sd * 0.3f, p, 0.5f);
                foreach (float x in new[] { -0.6f, 0f, 0.6f })
                {
                    float at = side * f.HipX + x * sw;
                    b.Box(at - 0.011f, at + 0.011f, 0.106f, 0.366f, -(sd + t + 0.009f), -(sd + t - 0.01f), light, 0.3f);
                }
                foreach (float y in new[] { 0.128f, 0.308f })
                    Limb(b, f, side, sw + t + 0.005f, y, y + 0.026f, -(sd + t + 0.013f), sd + t + 0.002f, Leather, 0.6f);
                break;
            default:
                Limb(b, f, side, sw + t, 0.09f, 0.416f, -(sd + t), sd + t, p, 0.12f);
                Limb(b, f, side, sw + t + 0.005f, 0.086f, 0.11f, -(sd + t + 0.005f), sd + t + 0.005f, dark, 0.12f);
                Ridge(b, f, side, 0.011f, 0.114f, 0.35f, sd + t + 0.01f, 0.018f, light);
                break;
        }
    }

    // ---------------- der Arm in der Ich-Sicht ----------------

    /// <summary>
    /// Ärmel, Bündchen und Armschutz des eigenen Arms, passend zur Figur: erst Haut oder Kleidung, darüber die Rüstung an Schulter,
    /// Ober- und Unterarm. Die Stücke laufen am Arm von der Schulter (0) bis zum Handgelenk (0,44).
    /// </summary>
    public static ArmDress Forearm(Appearance look, IReadOnlyList<ushort>? worn, IReadOnlyList<ItemStack>? parts = null)
    {
        var o = Outfit.Of(worn, parts);
        var shoulder = o.Armor[ArmorSpot.Shoulders];
        var upper = o.Armor[ArmorSpot.UpperArms];
        var fore = o.Armor[ArmorSpot.Forearms];
        var skin = ColorOf(look, Feature.Skin);
        var rings = new List<ArmRing>();
        float wide; // Dicke dessen, was schon anliegt; die Rüstung rechnet darauf
        switch (o.Coat != 0 ? o.Coat : o.Shirt)
        {
            case ItemIds.Parka:
                rings.Add(new ArmRing(wide = 1.13f, 0, 0.44f, ParkaHide, 0.7f));
                if (!fore.Any) rings.Add(new ArmRing(1.3f, 0.384f, 0.4435f, FurTrim, 0.8f, FigurePattern.Fur));
                break;
            case ItemIds.LinenShirt:
                rings.Add(new ArmRing(wide = 1.0f, 0, 0.44f, Tinted(o, ShirtSlot, Linen).Darkened(0.05f), 1, FigurePattern.Woven));
                if (!fore.Any) rings.Add(new ArmRing(1.1f, 0.4f, 0.442f, Tinted(o, ShirtSlot, Linen).Darkened(0.2f), 1, FigurePattern.Woven));
                break;
            case ItemIds.BeeJacket:
                rings.Add(new ArmRing(wide = 1.04f, 0, 0.44f, Canvas.Darkened(0.03f)));
                if (fore.Any) break;
                rings.Add(new ArmRing(1.18f, 0.29f, 0.443f, GloveLeather, 0.5f));
                rings.Add(new ArmRing(1.24f, 0.286f, 0.304f, GloveLeather.Darkened(0.25f), 0.5f));
                break;
            case ItemIds.FurCoat:
                rings.Add(new ArmRing(wide = 1.12f, 0, 0.44f, Fur, 0.8f, FigurePattern.Fur));
                if (!fore.Any) rings.Add(new ArmRing(1.3f, 0.372f, 0.4435f, FurTrim, 0.8f, FigurePattern.Fur));
                break;
            default: // Weste, Umhang oder nichts: der Arm ist bloß
                wide = GarbSleeve(rings, o, fore.Any);
                if (wide == 0) rings.Add(new ArmRing(wide = 0.86f, 0, 0.445f, skin, 0.4f, FigurePattern.Skin, Taper: 0.84f));
                break;
        }

        const float top = 0.07f, elbow = 0.214f, end = 0.432f; // bis ans Handgelenk: in der Ruhelage sieht man nur das letzte Stück
        void Soft(SpotArmor spot, float from, float to)
        {
            if (spot.ShownPadding is { } stuff)
            {
                var (c, grain, pattern) = PadCloth(stuff, spot.Tint);
                rings.Add(new ArmRing(wide + 0.08f, from, to, c, grain, pattern));
                rings.Add(new ArmRing(wide + 0.11f, to - 0.018f, to - 0.003f, PadTrim(stuff, spot.Tint), grain, pattern));
            }
            if (spot.Chain is { } chain) rings.Add(new ArmRing(wide + 0.13f, from, to, MetalColor(chain), 0.5f, FigurePattern.Rings));
        }
        Soft(shoulder, 0, top);
        Soft(upper, top, elbow);
        Soft(fore, elbow, end);
        if (fore is { Chain: not null, HasOuter: false }) rings.Add(new ArmRing(wide + 0.19f, 0.405f, 0.437f, Leather, 0.6f));

        if (shoulder.Plate is { } sm) rings.Add(new ArmRing(wide + 0.3f, 0, top - 0.004f, PlateColor(sm), 0.4f));
        if (upper.Plate is { } um)
        {
            var c = PlateColor(um);
            var light = c.Lightened(0.22f);
            switch (um.Style)
            {
                case ToolStyle.Hammered:
                    rings.Add(new ArmRing(wide + 0.18f, 0.1f, 0.14f, c, 0.9f));
                    rings.Add(new ArmRing(wide + 0.22f, 0.112f, 0.126f, light, 0.5f));
                    break;
                case ToolStyle.Cast:
                    rings.Add(new ArmRing(wide + 0.17f, 0.085f, 0.2f, c, 0.25f));
                    rings.Add(new ArmRing(wide + 0.21f, 0.083f, 0.1f, light, 0.25f));
                    rings.Add(new ArmRing(wide + 0.22f, 0.186f, 0.202f, light, 0.25f));
                    break;
                case ToolStyle.Forged:
                    rings.Add(new ArmRing(wide + 0.17f, 0.08f, 0.205f, c, 0.5f));
                    rings.Add(new ArmRing(wide + 0.21f, 0.092f, 0.108f, c.Darkened(0.32f), 0.3f));
                    rings.Add(new ArmRing(wide + 0.22f, 0.174f, 0.19f, c.Darkened(0.32f), 0.3f));
                    break;
                default:
                    rings.Add(new ArmRing(wide + 0.2f, top + 0.006f, 0.2f, c, 0.12f));
                    break;
            }
        }
        if (shoulder.IsLate) LateRings(rings, wide + 0.24f, 0, top - 0.004f, shoulder.Hide, false); // späte Rüstungen
        if (upper.IsLate) LateRings(rings, wide + 0.18f, top + 0.006f, elbow - 0.004f, upper.Hide, false);
        if (fore.IsLate) LateRings(rings, wide + 0.18f, elbow + 0.004f, end, fore.Hide, true);
        // gehärtetes Leder
        if (shoulder.IsLeather)
        {
            int at = rings.Count;
            ArmCapLeather(rings, wide + 0.3f, top - 0.004f);
            if (shoulder.IsPelt) Furry(rings, at, shoulder.Hide);
        }
        if (upper.IsLeather)
        {
            int at = rings.Count;
            ArmLeather(rings, wide + 0.18f, top + 0.006f, elbow - 0.004f, false);
            if (upper.IsPelt) Furry(rings, at, upper.Hide);
        }
        if (fore.IsLeather)
        {
            int at = rings.Count;
            ArmLeather(rings, wide + 0.18f, elbow + 0.004f, end, true);
            if (fore.IsPelt) Furry(rings, at, fore.Hide);
        }
        // Schuppen, Lamellen und Brigantine
        if (shoulder is { Outer: { } shoulderMetal, Form: not ArmorForm.Plate }) ArmCap(rings, shoulder.Form, shoulderMetal, wide + 0.3f, top - 0.004f);
        if (upper is { Outer: { } upperMetal, Form: not ArmorForm.Plate }) ArmForm(rings, upper.Form, upperMetal, wide + 0.18f, top + 0.006f, elbow - 0.004f, false);
        if (fore is { Outer: { } foreMetal, Form: not ArmorForm.Plate }) ArmForm(rings, fore.Form, foreMetal, wide + 0.18f, elbow + 0.004f, end, true);
        if (o.Hands == ItemIds.LeatherGloves && !fore.Any && o.Coat == 0) rings.Add(new ArmRing(wide + 0.26f, 0.39f, 0.443f, Gloves.Darkened(0.12f), 0.5f));
        WristRings(rings, o, wide); // Armschmuck (PlayerModel.Jewels.cs)
        var bare = o.Hands == ItemIds.LeatherGloves ? new ArmDress(rings, Gloves, 0.5f, 0.006f, FigurePattern.Leather)
            : o.Hands == ItemIds.FurMittens ? new ArmDress(rings, Fur, 0.8f, 0.016f, FigurePattern.Fur)
            : o.Shirt == ItemIds.BeeJacket ? new ArmDress(rings, GloveLeather, 0.5f, 0.004f, FigurePattern.Leather)
            : GarbHand(rings, o, wide, skin) ?? new ArmDress(rings, skin, 0.4f, 0);
        if (fore.Plate is not { } fm) return bare;
        var p = PlateColor(fm);
        var bright = p.Lightened(0.22f);
        switch (fm.Style)
        {
            case ToolStyle.Hammered:
                rings.Add(new ArmRing(wide + 0.18f, end - 0.11f, end - 0.005f, p, 0.9f));
                rings.Add(new ArmRing(wide + 0.23f, end - 0.05f, end - 0.032f, bright, 0.5f));
                break;
            case ToolStyle.Cast:
                rings.Add(new ArmRing(wide + 0.17f, end - 0.16f, end - 0.005f, p, 0.25f));
                rings.Add(new ArmRing(wide + 0.22f, end - 0.166f, end - 0.142f, bright, 0.25f));
                rings.Add(new ArmRing(wide + 0.23f, end - 0.026f, end + 0.002f, bright, 0.25f));
                break;
            case ToolStyle.Forged:
                rings.Add(new ArmRing(wide + 0.17f, end - 0.175f, end - 0.004f, p, 0.5f));
                rings.Add(new ArmRing(wide + 0.22f, end - 0.158f, end - 0.14f, Leather, 0.6f));
                rings.Add(new ArmRing(wide + 0.23f, end - 0.04f, end - 0.022f, Leather, 0.6f));
                break;
            default:
                rings.Add(new ArmRing(wide + 0.36f, 0.19f, 0.236f, bright, 0.12f));
                rings.Add(new ArmRing(wide + 0.22f, 0.23f, 0.4f, p, 0.12f));
                rings.Add(new ArmRing(wide + 0.36f, 0.384f, 0.446f, p.Darkened(0.12f), 0.12f));
                rings.Add(new ArmRing(wide + 0.4f, 0.386f, 0.402f, bright, 0.12f));
                return new ArmDress(rings, p.Darkened(0.08f), 0.12f, 0.007f);
        }
        return bare;
    }
}
