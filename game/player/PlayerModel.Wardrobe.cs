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
/// Die Garderobe an der Figur (<see cref="Wardrobe"/>): Hemden, Westen, Kleider, Mäntel, Hosen, Röcke, Schuhe und Handschuhe nach ihrem Schnitt. Kopf und Gesicht stehen in
/// PlayerModel.Wardrobe.Head.cs, was über allem liegt (Schulter, Gürtel, Anstecker) in PlayerModel.Wardrobe.Over.cs. Alle Säume (Kittel, Rock, Kleid, Mantel) kennen einander:
/// der äußere fällt immer weiter als der innere, unter Rüstung liegen sie an (<see cref="HemsOf"/>).
/// </summary>
internal static partial class PlayerShapes
{
    private const int HatSlot = 3, ShirtSlot = 4, LegsSlot = 5, FeetSlot = 6;

    /// <summary>Stoff an der Figur: Farbton, Körnung, Muster.</summary>
    private readonly record struct Cloth(Color Color, float Grain, FigurePattern Pattern = FigurePattern.None)
    {
        public Cloth Dark(float by) => this with { Color = Color.Darkened(by) };
        public Cloth Light(float by) => this with { Color = Color.Lightened(by) };
    }

    private static Color DyeTone(Dye d)
    {
        var (r, g, b) = Dyes.Rgb(d);
        return new Color(r / 255f, g / 255f, b / 255f);
    }

    /// <summary>Der Farbton eines alten Leinenstücks: gefärbt die Farbe, sonst sein eigener.</summary>
    private static Color Tinted(Outfit o, int slot, Color plain) => o.DyeAt(slot) is { } d ? DyeTone(d) : plain;

    private static Cloth Paint(Outfit o, int slot, Fab fab)
    {
        var (weave, rgb) = Wardrobe.Fabrics[(int)fab];
        var color = new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
        if (fab is Fab.Linen or Fab.Hem or >= Fab.Knit && o.DyeAt(slot) is { } d) color = fab is Fab.Hem or Fab.KnitHem or Fab.LodenHem ? DyeTone(d).Darkened(0.3f) : DyeTone(d);
        return weave switch
        {
            Weave.Fur => new(color, 0.8f, FigurePattern.Fur),
            Weave.Straw => new(color, 0.6f, FigurePattern.Straw),
            Weave.Silk => new(color, 0.35f),
            Weave.Leather => new(color, 0.55f),
            Weave.Metal or Weave.Glass => new(color, 0.15f),
            Weave.Petal or Weave.Bone or Weave.Wood => new(color, 0.45f),
            Weave.Denim => new(color, 0.7f, FigurePattern.Denim),
            Weave.Check => new(color, 0.5f, FigurePattern.Check),
            Weave.Knit => new(color, 0.8f, FigurePattern.Knit),
            Weave.Nylon or Weave.Reflex => new(color, 0.25f),
            Weave.Plastic => new(color, 0.14f),
            _ => new(color, 1),
        };
    }

    private sealed partial class Builder
    {
        public void Box(float x0, float x1, float y0, float y1, float z0, float z1, Cloth c) => Box(x0, x1, y0, y1, z0, z1, c.Color, c.Grain, c.Pattern);
        public void Mid(float half, float y0, float y1, float z0, float z1, Cloth c) => Mid(half, y0, y1, z0, z1, c.Color, c.Grain, c.Pattern);

        /// <summary>Mittig und vorn wie hinten gleich tief.</summary>
        public void Hull(float half, float y0, float y1, float deep, Cloth c) => Mid(half, y0, y1, -deep, deep, c.Color, c.Grain, c.Pattern);
        public void Side(int side, float inner, float outer, float y0, float y1, float z0, float z1, Cloth c) => Side(side, inner, outer, y0, y1, z0, z1, c.Color, c.Grain, c.Pattern);
        public void Both(float inner, float outer, float y0, float y1, float z0, float z1, Cloth c) => Both(inner, outer, y0, y1, z0, z1, c.Color, c.Grain, c.Pattern);
        public void Round(Cloth c, params Ring[] rings) => Round(c.Color, c.Grain, c.Pattern, rings);
        public void Wrap(float from, float to, float lift, float sunk, Cloth c, params Ring[] rings) => Wrap(from, to, lift, sunk, c.Color, c.Grain, c.Pattern, rings);
        public void Wraps(float from, float to, float lift, float sunk, Cloth c, params Ring[] rings) => Wraps(from, to, lift, sunk, c.Color, c.Grain, c.Pattern, rings);
        public void Loft(Vector3[][] rings, Cloth c) => Loft(rings, c.Color, c.Grain, c.Pattern);

        /// <summary>Ein Stück aus Rechtecken übereinander: je Höhe von links nach rechts und von vorn nach hinten.</summary>
        public void Drop(Cloth c, params (float Y, float X0, float X1, float Z0, float Z1)[] rows) =>
            Loft(Array.ConvertAll(rows, r => new[] { new Vector3(r.X0, r.Y, r.Z0), new Vector3(r.X1, r.Y, r.Z0), new Vector3(r.X1, r.Y, r.Z1), new Vector3(r.X0, r.Y, r.Z1) }), c);

        /// <summary>Ein Zipfel, Horn oder Strick entlang eines Weges, an jedem Punkt so dick wie angegeben.</summary>
        public void Stalk(Cloth c, params (Vector3 At, float Half)[] path)
        {
            var rings = new Vector3[path.Length][];
            for (int i = 0; i < path.Length; i++)
            {
                var d = (path[Math.Min(i + 1, path.Length - 1)].At - path[Math.Max(i - 1, 0)].At).Normalized();
                var v = MathF.Abs(d.Z) > 0.95f ? Vector3.Down : Vector3.Back;
                v = (v - d * v.Dot(d)).Normalized();
                var u = d.Cross(v);
                var (at, h) = path[i];
                rings[i] = [at - u * h - v * h, at + u * h - v * h, at + u * h + v * h, at - u * h + v * h];
            }
            Loft(rings, c);
        }
    }

    private static void Shell(Builder b, Frame f, float g, float bottom, Cloth c) => Shell(b, f, g, bottom, c.Color, c.Grain, c.Pattern);
    private static void Front(Builder b, Frame f, float g, float x0, float x1, float y0, float y1, float lift, Cloth c) => Front(b, f, g, x0, x1, y0, y1, lift, c.Color, c.Grain);
    private static void Limb(Builder b, Frame f, int side, float half, float y0, float y1, float deep, Cloth c) => Limb(b, f, side, half, y0, y1, -deep, deep, c.Color, c.Grain, c.Pattern);
    private static void Limb(Builder b, Frame f, int side, float half, float y0, float y1, float z0, float z1, Cloth c) => Limb(b, f, side, half, y0, y1, z0, z1, c.Color, c.Grain, c.Pattern);

    /// <summary>Ein Reif um den Arm (im Rahmen der Schulter), <paramref name="g"/> dicker als der Ärmel des bloßen Arms.</summary>
    private static void ArmHull(Builder b, Frame f, float g, float y0, float y1, Cloth c) => b.Mid(f.Arm + g, y0, y1, -(f.Arm + 0.003f + g), f.Arm - 0.012f + g, c);

    // ---------------- Dicken ----------------

    private static float GarbTorso(Garb g, bool sleeve) => FashionTorso(g, sleeve) is > 0 and var thick ? thick : (g.Cut, Wardrobe.Fabrics[(int)g.Main].Weave) switch
    {
        (GarbCut.Coat, Weave.Fur) => sleeve ? 0.017f : 0.026f,
        (GarbCut.Coat, _) => sleeve ? 0.014f : 0.022f,
        (GarbCut.Vest, _) => sleeve ? 0.004f : 0.018f,
        (GarbCut.Dress, _) => sleeve ? 0.004f : 0.012f,
        (_, Weave.Leather) => sleeve ? 0.009f : 0.016f,
        (_, Weave.Wool) => sleeve ? 0.007f : 0.014f,
        _ => sleeve ? 0.004f : 0.01f,
    };

    private static float GarbLeg(Garb g) => FashionLeg(g) is > 0 and var thick ? thick : g.Cut == GarbCut.Skirt ? 0.012f : g.Has(Trimming.Tight) ? 0.004f : g.Has(Trimming.Wide) ? 0.014f
        : Wardrobe.Fabrics[(int)g.Main].Weave switch { Weave.Fur => 0.015f, Weave.Wool or Weave.Leather => 0.01f, _ => 0.008f };

    private static float GarbFoot(Garb g) => g.Cut switch { GarbCut.Boot => g.Has(Trimming.FurTrim) ? 0.026f : 0.022f, GarbCut.Shoe => 0.014f, GarbCut.Clogs => 0.012f, GarbCut.Socks => 0.008f, _ => 0 };

    // ---------------- Säume ----------------

    /// <summary>
    /// Ein Rock um die Schenkel: bis zur Höhe <paramref name="Low"/>, oben <paramref name="Base"/> von der Hüfte weg, ab <paramref name="From"/> abwärts um <paramref name="Slope"/>
    /// je Block weiter. Ohne <paramref name="Piece"/> zählt er nur für die Säume darüber.
    /// </summary>
    private readonly record struct Hem(Garb? Piece, int Slot, float Low, float Base, float Slope, float From)
    {
        public float At(float y) => Base + Slope * MathF.Max(0, From - y);
    }

    private const float KneeLine = 0.43f;

    /// <summary>Alle Röcke von innen nach außen; jeder steht vor dem darunter. Mit Rüstung an den Beinen enden sie über dem Knie und liegen an.</summary>
    private static List<Hem> HemsOf(Outfit o)
    {
        var hems = new List<Hem>(3);
        var thighs = o.Armor[ArmorSpot.Thighs];
        bool tucked = thighs.Padding is not null || thighs.Chain is not null; // Polster- und Kettenbeinlinge: der Rock steckt darin
        float legs = LegThick(o.Trousers) + 0.009f; // über Hose und Hosenbund
        bool girded = Girded(o), pressed = girded || Encased(o) || o.Coat == ItemIds.FurCoat;
        void Add(Garb? piece, int slot, float low, float lift, float slope)
        {
            if (tucked) return;
            if (girded) (low, slope) = (MathF.Max(low, 0.486f), 0);
            if (hems.Count > 0) (lift, slope) = (MathF.Max(lift, hems[^1].Base + 0.008f), MathF.Max(slope, hems[^1].Slope));
            hems.Add(new Hem(piece, slot, low, lift, slope, pressed ? 0.47f : 0.72f));
        }
        if (o.Trousers == ItemIds.GrassSkirt) Add(null, LegsSlot, 0.45f, 0.034f, 0);
        else if (Wardrobe.Info(o.Trousers) is { Cut: GarbCut.Skirt } skirt) Add(skirt, LegsSlot, 0.2f, 0.012f, 0.17f);
        if (Wardrobe.Info(o.Shirt) is { } s && (s.Cut == GarbCut.Dress || s.Has(Trimming.Long) && o.Coat == 0))
        {
            float g = GarbTorso(s, false);
            if (s.Cut == GarbCut.Dress) Add(s, ShirtSlot, s.Has(Trimming.Puffed) ? 0.07f : 0.15f, MathF.Max(g + 0.004f, legs), s.Has(Trimming.Puffed) ? 0.24f : 0.17f);
            else Add(s, ShirtSlot, s.Has(Trimming.Wide) ? 0.52f : s.Has(Trimming.Short) ? 0.6f : 0.56f, MathF.Max(g + 0.004f, legs), s.Has(Trimming.Wide) ? 0.09f : 0.05f);
        }
        if (Wardrobe.Info(o.Coat) is { } c && c.Has(Trimming.Long))
            Add(c, Garments.CoatSlot, Wardrobe.Fabrics[(int)c.Main].Weave == Weave.Fur ? 0.44f : c.Has(Trimming.Buttons) ? 0.36f : 0.2f, GarbTorso(c, false) + 0.006f, c.Has(Trimming.Buttons) ? 0.09f : 0.12f);
        else if (o.Coat == ItemIds.FurCoat) Add(null, Garments.CoatSlot, 0.486f, 0.031f, 0);
        return hems;
    }

    /// <summary>Rüstung an den Beinen: Röcke enden über dem Knie, Stulpen und weite Beine fallen weg.</summary>
    private static bool Girded(Outfit o) => o.Armor[ArmorSpot.Thighs].Any || o.Armor[ArmorSpot.Knees].Any || o.Armor[ArmorSpot.Shins].Any;

    /// <summary>So weit rückt die Beinrüstung vor die Röcke.</summary>
    private static float HemLift(Outfit o)
    {
        float lift = 0;
        foreach (var hem in HemsOf(o))
            if (hem.Piece is not null) lift = MathF.Max(lift, hem.Base + 0.012f);
        return lift;
    }

    /// <summary>Wie weit der Hüftteil eines Stücks aufträgt, damit er über allem liegt, was darunter fällt.</summary>
    private static float HipOver(Outfit o, int slot, float least)
    {
        foreach (var hem in HemsOf(o))
            if (hem.Slot == slot) return MathF.Max(least, hem.Base - 0.003f);
        return least;
    }

    /// <summary>Die Röcke aus der Garderobe: je Seite eine Bahn am Rockgelenk bis zum Knie und eine am Schienbein, dazu Falten und Saum.</summary>
    private static void Skirts(Builder b, Frame f, Outfit o)
    {
        var hems = HemsOf(o);
        for (int k = 0; k < hems.Count; k++)
        {
            if (hems[k].Piece is not { } g) continue;
            var hem = hems[k];
            if (k + 1 < hems.Count && hems[k + 1].Low <= hem.Low) continue; // ganz unter dem äußeren
            var main = Paint(o, hem.Slot, g.Main);
            var second = Paint(o, hem.Slot, g.Second);
            var trim = Paint(o, hem.Slot, g.Trim);
            bool coat = g.Cut == GarbCut.Coat, tunic = g.Cut == GarbCut.Shirt, open = coat && g.Has(Trimming.Open), gown = g.Cut == GarbCut.Dress && g.Has(Trimming.Open);
            var edge = g.Has(Trimming.FurTrim) ? second : gown ? trim : coat && !open ? main.Dark(0.22f) : second;
            bool fur = edge.Pattern == FigurePattern.Fur;
            for (int side = -1; side <= 1; side += 2)
            {
                float step = side > 0 ? 0.002f : 0;
                // ein Stück Bahn zwischen zwei Höhen; vorn offen lässt es dort einen Spalt
                void Strip(float low, float high, float lift, float gap, Cloth c)
                {
                    float[] ys = high > hem.From + 0.02f && low < hem.From - 0.02f ? [low, hem.From, high] : [low, high];
                    float Out(float y) => hem.At(y) + lift + step;
                    (float, float, float, float, float) Row(float y, float inner, float z0, float z1)
                    {
                        float outer = f.Hip + Out(y);
                        return side > 0 ? (y, inner, outer, z0, z1) : (y, -outer, -inner, z0, z1);
                    }
                    if (gap <= 0)
                    {
                        b.Drop(c, Array.ConvertAll(ys, y => Row(y, -0.006f, -(f.HipDeep + Out(y)), f.HipDeep + Out(y))));
                        return;
                    }
                    b.Drop(c, Array.ConvertAll(ys, y => Row(y, gap, -(f.HipDeep + Out(y)), 0.01f)));
                    b.Drop(c, Array.ConvertAll(ys, y => Row(y, -0.006f, 0, f.HipDeep + Out(y))));
                }
                void Pleats(float low, float high)
                {
                    foreach (float at in tunic ? (float[])[0.6f] : [0.3f, 0.66f])
                    foreach (int way in (int[])[-1, 1])
                    {
                        (float, float, float, float, float) Row(float y)
                        {
                            float x = side * at * (f.Hip + hem.At(y)), z = f.HipDeep + hem.At(y) + step;
                            return way < 0 ? (y, x - 0.006f, x + 0.006f, -(z + 0.0035f), -(z - 0.012f)) : (y, x - 0.006f, x + 0.006f, z - 0.012f, z + 0.0035f);
                        }
                        b.Drop(main.Dark(0.18f), Row(low), Row(high));
                    }
                }
                float gap = open ? 0.05f : 0, bottom = MathF.Max(hem.Low, KneeLine);
                OnSkirt(b, f, side);
                Strip(bottom, 0.8f, 0, gap, main);
                if (!fur && main.Pattern == FigurePattern.None) Pleats(bottom + 0.004f, 0.74f);
                float wide = fur ? 0.05f : g.Cut == GarbCut.Dress ? 0.034f : 0.022f, stands = fur ? 0.01f : 0.004f;
                if (hem.Low >= KneeLine) Strip(hem.Low - 0.004f, hem.Low + wide, stands, gap, edge);
                // Kante vorn: Pelz, Goldborte oder die helle Vorderbahn des Festkleids
                void Facing(float low, float high)
                {
                    if (!open && !gown) return;
                    (float, float, float, float, float) Row(float y, float x0, float x1, float lift)
                    {
                        float z = f.HipDeep + hem.At(y) + step + lift;
                        return side > 0 ? (y, x0, x1, -z, -(z - 0.02f)) : (y, -x1, -x0, -z, -(z - 0.02f));
                    }
                    if (open) b.Drop(edge, Row(low, gap - 0.008f, gap + (fur ? 0.034f : 0.016f), stands), Row(high, gap - 0.008f, gap + (fur ? 0.034f : 0.016f), stands));
                    else
                    {
                        float a = 0.05f + (0.74f - low) * 0.1f, c = 0.05f + (0.74f - high) * 0.1f;
                        b.Drop(second, Row(low, -0.004f, a, 0.004f), Row(high, -0.004f, c, 0.004f));
                        b.Drop(trim, Row(low, a - 0.004f, a + 0.01f, 0.007f), Row(high, c - 0.004f, c + 0.01f, 0.007f));
                    }
                }
                Facing(bottom, 0.738f);
                if (hem.Low < KneeLine)
                {
                    OnShin(b, f, side);
                    Strip(hem.Low, KneeLine + 0.05f, -0.005f, gap, main);
                    if (!fur && main.Pattern == FigurePattern.None) Pleats(hem.Low + 0.004f, KneeLine + 0.02f);
                    Facing(hem.Low, KneeLine + 0.01f);
                    Strip(hem.Low - 0.004f, hem.Low + wide, stands, gap, edge);
                    if (g.Cut == GarbCut.Dress) Strip(hem.Low + wide + 0.014f, hem.Low + wide + 0.022f, 0.002f, gap, edge);
                }
            }
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Oberkörper ----------------

    private static void Buckled(Builder b, float half, float deep, float y0, float y1, Cloth strap, Cloth metal)
    {
        b.Hull(half, y0, y1, deep, strap);
        b.Mid(0.026f, y0 - 0.005f, y1 + 0.005f, -(deep + 0.008f), -deep + 0.006f, metal);
        b.Mid(0.015f, y0 + 0.006f, y1 - 0.006f, -(deep + 0.0105f), -deep + 0.006f, strap.Dark(0.3f));
    }

    /// <summary>Hemd, Weste oder Kleid. <paramref name="under"/>: unter einem offenen Mantel, ohne alles, was aufträgt.</summary>
    private static void GarbTop(Builder b, Frame f, Outfit o, Garb s, bool under)
    {
        if (s.Look != Fashion.None) { FashionTop(b, f, o, s, under); return; } // moderne Kleidung: PlayerModel.Fashion.cs
        float g = GarbTorso(s, false), st = GarbTorso(s, true);
        bool encased = Encased(o), bare = !encased, longHem = s.Has(Trimming.Long) || s.Cut == GarbCut.Dress;
        var main = Paint(o, ShirtSlot, s.Main);
        var second = Paint(o, ShirtSlot, s.Second);
        var trim = Paint(o, ShirtSlot, s.Trim);
        bool parti = s.Has(Trimming.Parti), fur = s.Has(Trimming.FurTrim);
        b.On(Bone.Body, Vector3.Zero);
        if (s.Cut == GarbCut.Vest) VestBody(b, f, s, g, encased, main, second, trim);
        else
        {
            float hip = under ? g + 0.002f : HipOver(o, ShirtSlot, g + 0.002f);
            b.Hull(f.Hip + hip, longHem ? 0.724f : 0.836f, 0.921f, f.HipDeep + hip, main);
            Shell(b, f, g, 0.9f, main);
            if (!longHem) b.Hull(f.Hip + hip + 0.002f, 0.83f, 0.848f, f.HipDeep + hip + 0.002f, main.Dark(0.2f));
            if (parti) // rechts in der zweiten Farbe
            {
                const float d = 0.0016f;
                b.Side(1, 0, f.Hip + hip + d, 0.8345f, 0.9225f, -(f.HipDeep + hip + d), f.HipDeep + hip + d, second);
                b.Side(1, 0, f.Waist + g + d, 0.9f, 1.13f + g * 0.3f + d, -(f.WaistDeep + g + d), f.WaistDeep + g + d, second);
                b.Side(1, 0, f.Chest + g + d, 1.112f - g * 0.3f - d, 1.375f + g * 0.4f + d, -(f.ChestDeep + g + d), f.ChestDeep + g + d, second);
                b.Side(1, 0, f.Yoke + g + d, 1.36f, 1.43f + g * 0.6f + d, -(f.ChestDeep - 0.012f + g + d), f.ChestDeep - 0.012f + g + d, second);
            }
            if (bare) TopDetails(b, f, o, s, g, hip, under, main, second, trim);
        }

        bool bareArms = !o.Armor[ArmorSpot.UpperArms].Any && !o.Armor[ArmorSpot.Shoulders].Any && !under;
        var cloth = s.Cut == GarbCut.Vest ? second : main;
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            var c = parti && side < 0 ? second : cloth; // über Kreuz zum Rumpf
            var other = parti && side < 0 ? main : second;
            if (s.Has(Trimming.Short) && s.Has(Trimming.Long)) // die Tunika hat halbe Ärmel
            {
                b.Mid(f.Arm + 0.005f + st, -0.035f, 0.064f, -(f.Arm + 0.002f + st), f.Arm + 0.002f + st, c);
                b.Mid(f.Arm + st + 0.004f, -0.24f, 0, -(f.Arm + st), f.Arm + st, c);
                if (bareArms) b.Mid(f.Arm + st + 0.009f, -0.252f, -0.226f, -(f.Arm + st + 0.005f), f.Arm + st + 0.005f, second);
                continue;
            }
            Sleeve(b, f, st, c.Color.Darkened(0.05f), c.Grain, c.Pattern);
            if (s.Has(Trimming.Puffed) && bareArms) // gebauschter Oberarm, durch die Schlitze scheint der zweite Stoff
            {
                b.Drop(c, (-0.215f, -(f.Arm + 0.012f), f.Arm + 0.012f, -(f.Arm + 0.01f), f.Arm + 0.01f), (-0.15f, -(f.Arm + 0.036f), f.Arm + 0.036f, -(f.Arm + 0.034f), f.Arm + 0.034f),
                    (-0.02f, -(f.Arm + 0.034f), f.Arm + 0.034f, -(f.Arm + 0.032f), f.Arm + 0.032f), (0.075f, -(f.Arm - 0.004f), f.Arm - 0.004f, -(f.Arm - 0.004f), f.Arm - 0.004f));
                var slit = s.Main == Fab.SilkWhite ? main.Dark(0.2f) : second;
                foreach (float x in (float[])[-0.05f, 0, 0.05f])
                {
                    b.Box(x - 0.007f, x + 0.007f, -0.148f, -0.022f, -(f.Arm + 0.0385f), -(f.Arm + 0.02f), slit);
                    b.Box(x - 0.007f, x + 0.007f, -0.148f, -0.022f, f.Arm + 0.02f, f.Arm + 0.0385f, slit);
                    b.Side(side, f.Arm + 0.02f, f.Arm + 0.041f, -0.148f, -0.022f, x - 0.007f, x + 0.007f, slit);
                }
                ArmHull(b, f, 0.018f, -0.232f, -0.208f, trim);
            }
            if (s.Has(Trimming.Striped))
                for (float y = -0.075f; y > -0.43f; y -= 0.058f)
                    if (y > -0.27f ? bareArms : !ArmoredSleeves(o) && !under) b.Mid(f.Arm + st + 0.0015f, y - 0.022f, y, -(f.Arm + st), f.Arm + st - (y > -0.28f ? 0.002f : 0.0135f), second);
            if (ArmoredSleeves(o)) continue;
            if (s.Has(Trimming.Wide) && !under) // weiter Ärmel, am Bund gerafft
                b.Drop(c.Dark(0.03f), (-0.47f, -(f.Arm + 0.022f), f.Arm + 0.022f, -(f.Arm + 0.026f), f.Arm + 0.012f), (-0.4f, -(f.Arm + 0.026f), f.Arm + 0.026f, -(f.Arm + 0.028f), f.Arm + 0.018f),
                    (-0.24f, -(f.Arm + 0.004f), f.Arm + 0.004f, -(f.Arm + 0.004f), f.Arm + 0.002f));
            if (under) continue;
            float cuff = fur ? 0.026f : 0.013f;
            if (s.Has(Trimming.Cuff)) ArmHull(b, f, cuff, fur ? -0.508f : -0.503f, fur ? -0.442f : -0.448f, other);
            else ArmHull(b, f, 0.01f, -0.5f, -0.462f, c.Dark(0.2f));
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    private static void TopDetails(Builder b, Frame f, Outfit o, Garb s, float g, float hip, bool under, Cloth main, Cloth second, Cloth trim)
    {
        float deep = f.ChestDeep + g;
        if (s.Has(Trimming.Striped))
            for (float y = 0.944f; y < 1.41f; y += 0.058f)
            {
                var (half, z) = y < 1.108f ? (f.Waist, f.WaistDeep) : y < 1.37f ? (f.Chest, f.ChestDeep) : (f.Yoke, f.ChestDeep - 0.012f);
                b.Hull(half + g + 0.0016f, y, y + 0.022f, z + g + 0.0016f, second);
            }
        if (s.Has(Trimming.Laced)) // Schlitz mit Schnürung
        {
            bool dress = s.Cut == GarbCut.Dress;
            Front(b, f, g, -0.022f, 0.022f, dress ? 1.0f : 1.2f, 1.384f, 0.004f, dress ? second : main.Dark(0.18f));
            foreach (float y in dress ? (float[])[1.03f, 1.09f, 1.15f, 1.21f, 1.27f, 1.33f] : [1.232f, 1.29f, 1.348f]) Front(b, f, g, -0.034f, 0.034f, y, y + 0.01f, 0.009f, dress ? trim : second);
        }
        if (s.Has(Trimming.Buttons))
        {
            Front(b, f, g, -0.02f, 0.02f, 0.925f, 1.4f, 0.004f, s.Has(Trimming.Parti) ? trim.Dark(0.1f) : main.Dark(0.16f));
            for (float y = 0.96f; y < 1.38f; y += 0.075f) Front(b, f, g, -0.012f, 0.012f, y, y + 0.024f, 0.011f, trim);
        }
        if (s.Has(Trimming.FurTrim)) // Pelzkragen und Pelzleiste, dazu eine rote Stickborte
        {
            Front(b, f, g, -0.026f, 0.026f, 1.16f, 1.4f, 0.008f, second);
            b.Both(f.Neck - 0.004f, f.Neck + 0.062f, 1.41f, 1.484f, -(deep + 0.008f), 0.03f, second);
            b.Mid(f.Neck + 0.062f, 1.414f, 1.488f, 0.02f, deep + 0.006f, second);
            b.Hull(f.Chest + g + 0.002f, 1.145f, 1.163f, f.ChestDeep + g + 0.002f, trim);
        }
        else if (s.Has(Trimming.Collar) && Wardrobe.Fabrics[(int)s.Main].Weave == Weave.Silk) // liegender Kragen
        {
            b.Both(0.02f, f.Neck + 0.045f, 1.386f, 1.464f, -(deep + 0.006f), -f.ChestDeep + 0.04f, main.Light(0.2f));
            b.Both(0.018f, f.Neck + 0.048f, 1.38f, 1.39f, -(deep + 0.0085f), -f.ChestDeep + 0.03f, trim);
            Front(b, f, g, -0.01f, 0.01f, 0.93f, 1.38f, 0.004f, second);
        }
        else if (s.Has(Trimming.Collar)) b.Hull(f.Neck + 0.026f, 1.452f, 1.49f, f.Neck + 0.024f, second);
        else if (!s.Has(Trimming.Laced) && !s.Has(Trimming.Buttons)) // Halsausschnitt mit abgesetztem Besatz
        {
            var edge = s.Cut == GarbCut.Dress ? trim : second;
            b.Both(f.Neck - 0.008f, f.Neck + 0.03f, 1.396f, 1.446f + g, -(deep + 0.003f), 0.05f, edge);
            Front(b, f, g, -(f.Neck + 0.03f), f.Neck + 0.03f, 1.372f, 1.398f, 0.003f, edge);
        }
        if (s.Cut == GarbCut.Dress && s.Has(Trimming.Puffed)) // Mieder mit spitzem Einsatz
        {
            b.Drop(second, (0.94f, -0.012f, 0.012f, -(f.WaistDeep + g + 0.006f), -f.WaistDeep), (1.112f, -0.045f, 0.045f, -(f.WaistDeep + g + 0.006f), -f.WaistDeep));
            b.Drop(second, (1.108f, -0.045f, 0.045f, -(deep + 0.005f), -f.ChestDeep), (1.374f, -0.075f, 0.075f, -(deep + 0.005f), -f.ChestDeep));
            foreach (float y in (float[])[1.15f, 1.22f, 1.29f]) Front(b, f, g, -0.042f, 0.042f, y, y + 0.012f, 0.009f, trim);
        }
        if (s.Has(Trimming.Belted) && !under && o.Waist == 0) Buckled(b, f.Hip + hip + 0.006f, f.HipDeep + hip + 0.006f, 0.874f, 0.91f, s.Trim is Fab.ClothRed or Fab.SilkGold ? trim : Paint(o, ShirtSlot, Fab.Leather), Paint(o, ShirtSlot, Fab.Bronze));
    }

    /// <summary>Weste über einem hellen Hemd: vorn ein tiefer Ausschnitt, unten geschlossen.</summary>
    private static void VestBody(Builder b, Frame f, Garb s, float g, bool encased, Cloth main, Cloth second, Cloth trim)
    {
        Shell(b, f, 0.008f, 0.9f, second);
        float low = encased ? f.Waist + g : MathF.Max(f.Hip + 0.012f, f.Waist + g), lowDeep = encased ? f.WaistDeep + g : MathF.Max(f.HipDeep + 0.012f, f.WaistDeep + g), deep = f.ChestDeep + g;
        var edge = main.Dark(0.25f);
        b.Hull(low, 0.858f, 0.95f, lowDeep, main);
        b.Hull(f.Waist + g, 0.94f, 1.12f, f.WaistDeep + g, main);
        b.Hull(low + 0.004f, 0.852f, 0.872f, lowDeep + 0.004f, edge);
        b.Mid(f.Chest + g, 1.112f, 1.386f, -0.01f, deep, main);
        foreach (var (y0, y1, gap) in new (float, float, float)[] { (1.112f, 1.2f, 0), (1.198f, 1.262f, 0.024f), (1.26f, 1.324f, 0.046f), (1.322f, 1.386f, 0.066f) })
        {
            b.Both(gap, f.Chest + g, y0, y1, -deep, 0, main);
            if (gap > 0) b.Both(gap - 0.004f, gap + 0.016f, y0, y1, -(deep + 0.004f), -deep + 0.01f, edge);
        }
        float yoke = f.ChestDeep - 0.012f + g, top = encased ? 1.432f : 1.458f;
        b.Both(0.08f, f.Yoke + 0.004f, 1.38f, top, -yoke, yoke, main);
        b.Mid(0.09f, 1.38f, top - 0.004f, 0.04f, yoke - 0.002f, main);
        if (encased) return;
        if (s.Has(Trimming.Buttons))
        {
            b.Mid(0.005f, 0.876f, 0.95f, -(lowDeep + 0.003f), -lowDeep + 0.01f, edge);
            Front(b, f, g, -0.005f, 0.005f, 0.95f, 1.2f, 0.003f, edge);
            foreach (float y in (float[])[0.965f, 1.035f, 1.14f]) Front(b, f, g, 0.008f, 0.03f, y, y + 0.022f, 0.009f, trim);
            b.Both(0.075f, 0.17f, 0.905f, 0.925f, -(lowDeep + 0.006f), -lowDeep + 0.01f, edge); // Taschenklappen
        }
        else
        {
            Front(b, f, g, -0.012f, 0.012f, 0.95f, 1.2f, 0.003f, second);
            foreach (float y in (float[])[0.96f, 1.0f, 1.04f, 1.08f, 1.13f, 1.17f]) Front(b, f, g, -0.036f, 0.036f, y, y + 0.012f, 0.009f, trim);
            b.Both(f.Chest * 0.55f, f.Chest * 0.55f + 0.008f, 1.12f, 1.375f, -(deep + 0.003f), -deep + 0.01f, edge); // Teilungsnaht
        }
    }

    /// <summary>Mäntel: geschlossen mit Knöpfen oder Gürtel oder vorn offen mit Besatz.</summary>
    private static void GarbCoat(Builder b, Frame f, Outfit o, Garb c)
    {
        if (c.Look != Fashion.None) { FashionCoat(b, f, o, c); return; }
        const int slot = Garments.CoatSlot;
        float g = GarbTorso(c, false), hip = HipOver(o, slot, g), deep = f.ChestDeep + g;
        bool encased = Encased(o), chest = o.Armor[ArmorSpot.Chest].Any, open = c.Has(Trimming.Open) && !encased, longHem = c.Has(Trimming.Long);
        var main = Paint(o, slot, c.Main);
        var second = Paint(o, slot, c.Second);
        var trim = Paint(o, slot, c.Trim);
        bool fur = c.Has(Trimming.FurTrim);
        b.On(Bone.Body, Vector3.Zero);
        if (open)
        {
            const float gap = 0.05f;
            foreach (var (y0, y1, half, z) in new (float, float, float, float)[]
                { (0.728f, 0.925f, f.Hip + hip, f.HipDeep + hip), (0.9f, 1.13f, f.Waist + g, f.WaistDeep + g), (1.108f, 1.384f, f.Chest + g, deep), (1.36f, 1.44f, f.Yoke + g, deep - 0.012f) })
            {
                b.Both(y0 > 1.3f ? f.Neck - 0.01f : gap, half, y0, y1, -z, 0.01f, main);
                b.Mid(half, y0, y1, 0, z, main);
                if (y0 < 1.3f) b.Both(gap - 0.008f, gap + (fur ? 0.034f : 0.016f), y0 + 0.002f, y1 - 0.002f, -(z + (fur ? 0.01f : 0.004f)), -z + 0.012f, second);
            }
            b.Mid(f.Yoke - 0.05f, 1.42f, 1.466f, 0.02f, deep - 0.03f, main);
        }
        else
        {
            Shell(b, f, g, 0.9f, main);
            b.Hull(f.Hip + hip, 0.728f, 0.925f, f.HipDeep + hip, main);
            if (!longHem) b.Hull(f.Hip + hip + 0.004f, 0.722f, 0.748f, f.HipDeep + hip + 0.004f, second);
        }
        if (!encased && !open)
        {
            if (fur)
            {
                Front(b, f, g, -0.028f, 0.028f, 0.93f, 1.4f, 0.01f, second);
                foreach (float y in (float[])[1.0f, 1.12f, 1.24f, 1.34f]) Front(b, f, g, -0.045f, 0.045f, y, y + 0.016f, 0.016f, trim);
            }
            else Front(b, f, g, c.Has(Trimming.Buttons) ? -0.022f : -0.008f, c.Has(Trimming.Buttons) ? 0.022f : 0.008f, 0.93f, 1.4f, 0.004f, main.Dark(0.18f));
            if (c.Has(Trimming.Buttons))
            {
                float hipDeep = f.HipDeep + hip;
                foreach (float x in longHem ? (float[])[-0.05f, 0.05f] : [0]) // der Ölmantel zweireihig
                {
                    foreach (float y in (float[])[0.97f, 1.07f, 1.17f, 1.27f, 1.36f]) Front(b, f, g, x - 0.012f, x + 0.012f, y, y + 0.024f, 0.011f, trim);
                    foreach (float y in (float[])[0.77f, 0.87f]) b.Box(x - 0.012f, x + 0.012f, y, y + 0.024f, -(hipDeep + 0.01f), -hipDeep + 0.006f, trim);
                }
                b.Both(0.085f, 0.19f, 0.83f, 0.85f, -(hipDeep + 0.008f), -hipDeep + 0.006f, second); // Taschenklappen
                if (longHem && o.Shoulder == 0) // Regenschutz über den Schultern
                {
                    b.Hull(f.Yoke + g + 0.007f, 1.29f, 1.436f + g * 0.6f, deep + 0.006f, main.Light(0.04f));
                    b.Hull(f.Yoke + g + 0.009f, 1.284f, 1.297f, deep + 0.009f, main.Dark(0.2f));
                }
            }
            if (c.Has(Trimming.Belted) && o.Waist == 0) Buckled(b, f.Hip + hip + 0.007f, f.HipDeep + hip + 0.007f, 0.868f, 0.922f, trim, Paint(o, slot, fur ? Fab.Bone : Fab.Bronze));
        }
        // Kragen
        if (fur)
        {
            if (chest || o.Shoulder != 0) b.Mid(f.Neck + 0.036f, 1.45f, 1.5f, -(f.Neck + 0.028f), f.Neck + 0.04f, second);
            else
            {
                b.Mid(f.Neck + 0.1f, 1.41f, 1.504f, 0.03f, deep + 0.018f, second);
                b.Both(open ? f.Neck - 0.03f : f.Neck - 0.004f, f.Neck + 0.104f, 1.386f, 1.493f, -(deep + 0.012f), 0.042f, second.Light(0.04f));
            }
        }
        else if (c.Has(Trimming.Collar)) b.Mid(f.Neck + 0.042f, 1.446f, 1.503f, open ? -0.02f : -(f.Neck + 0.032f), f.Neck + 0.042f, longHem && !open ? main.Dark(0.12f) : second);
        if (c.Has(Trimming.Hooded) && o.Shoulder == 0 && !Hooded(o)) // die Kapuze liegt im Rücken
        {
            float back = f.ChestDeep + MathF.Max(g, TorsoOver(o)) - 0.004f;
            b.Drop(main.Dark(0.08f), (1.21f, -0.045f, 0.045f, back, back + 0.032f), (1.32f, -0.115f, 0.115f, back, back + 0.05f), (1.45f, -0.135f, 0.135f, back, back + 0.054f));
            b.Mid(0.148f, 1.43f, 1.478f, back - 0.002f, back + 0.064f, second);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            Sleeve(b, f, GarbTorso(c, true), main.Color, main.Grain, main.Pattern);
            if (ArmoredSleeves(o)) continue;
            if (c.Has(Trimming.Open)) // weite Ärmel, unten offen
            {
                b.Drop(main.Dark(0.04f), (-0.46f, -(f.Arm + 0.04f), f.Arm + 0.04f, -(f.Arm + 0.044f), f.Arm + 0.034f), (-0.22f, -(f.Arm + 0.016f), f.Arm + 0.016f, -(f.Arm + 0.014f), f.Arm + 0.014f));
                ArmHull(b, f, fur ? 0.05f : 0.044f, fur ? -0.478f : -0.468f, -0.43f, second);
                continue;
            }
            if (fur) ArmHull(b, f, 0.03f, -0.51f, -0.432f, second);
            else ArmHull(b, f, 0.02f, -0.504f, c.Has(Trimming.Hooded) ? -0.45f : -0.43f, c.Has(Trimming.Buttons) && longHem ? main.Dark(0.12f) : second);
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Beine ----------------

    private static void GarbLegs(Builder b, Frame f, Outfit o, Garb t)
    {
        if (t.Look != Fashion.None) { FashionLegs(b, f, o, t); return; }
        float g = GarbLeg(t);
        bool encased = Encased(o), girded = Girded(o), covered = HemsOf(o).Exists(h => h.Low < 0.5f);
        var main = Paint(o, LegsSlot, t.Main);
        var second = Paint(o, LegsSlot, t.Second);
        var trim = Paint(o, LegsSlot, t.Trim);
        b.On(Bone.Body, Vector3.Zero);
        if (t.Cut == GarbCut.Skirt)
        {
            float w = HipOver(o, LegsSlot, g);
            b.Hull(f.Hip + w, 0.724f, 0.921f, f.HipDeep + w, main);
            b.Hull(f.Hip + w + 0.004f, 0.888f, encased ? 0.912f : 0.93f, f.HipDeep + w + 0.004f, second);
            return;
        }
        bool parti = t.Has(Trimming.Parti), tight = t.Has(Trimming.Tight), breeches = t.Has(Trimming.Short), hide = main.Pattern == FigurePattern.Fur;
        b.Hull(f.Hip + g, 0.724f, 0.921f, f.HipDeep + g, main);
        if (parti) b.Side(1, 0, f.Hip + g + 0.0016f, 0.7225f, 0.9225f, -(f.HipDeep + g + 0.0016f), f.HipDeep + g + 0.0016f, second);
        float band = g + 0.004f;
        b.Hull(f.Hip + band, 0.89f, encased ? 0.912f : 0.932f, f.HipDeep + band, parti || breeches ? trim : main.Dark(0.26f));
        if (!encased)
        {
            float z = f.HipDeep + band;
            if (t.Has(Trimming.Buttons)) // Hosenlatz mit Knopfreihen
            {
                b.Mid(0.095f, 0.8f, 0.915f, -(z + 0.004f), -z + 0.01f, main.Dark(0.12f));
                foreach (float x in (float[])[0.03f, 0.078f]) b.Both(x - 0.009f, x + 0.009f, 0.878f, 0.896f, -(z + 0.011f), -z + 0.01f, trim);
            }
            else if (!breeches && !parti && !hide)
            {
                b.Box(-0.028f, -0.014f, 0.83f, 0.9f, -(z + 0.007f), -z + 0.006f, second.Light(0.1f));
                b.Box(0.008f, 0.022f, 0.848f, 0.904f, -(z + 0.009f), -z + 0.006f, second.Light(0.1f));
            }
            if (t.Has(Trimming.Patched) && t.Main != Fab.LeatherTan) b.Side(1, 0.05f, 0.17f, 0.76f, 0.86f, f.HipDeep, f.HipDeep + g + 0.006f, second); // Hosenboden
        }
        float w0 = f.Thigh, d = f.ThighDeep, sw = w0 - 0.011f, sd = d - 0.012f;
        bool boots = Wardrobe.Info(o.Shoes) is { Cut: GarbCut.Boot } || o.Shoes == ItemIds.FurBoots;
        var (half, front, back) = FootOf(f);
        for (int side = -1; side <= 1; side += 2)
        {
            var c = parti && side > 0 ? second : main;
            OnThigh(b, f, side);
            Limb(b, f, side, w0 + g, 0.372f, 0.778f, d + g, c);
            if (breeches && !girded && !covered) // gebauschte Kniehose mit Streifen
            {
                const float puff = 0.036f;
                void Bulge(float y0, float y1, float a, float e, Cloth cloth)
                {
                    float inner0 = MathF.Max(0.003f, f.HipX - w0 - a), inner1 = MathF.Max(0.003f, f.HipX - w0 - e), outer0 = f.HipX + w0 + a, outer1 = f.HipX + w0 + e;
                    b.Drop(cloth, side > 0 ? (y0, inner0, outer0, -(d + a), d + a) : (y0, -outer0, -inner0, -(d + a), d + a), side > 0 ? (y1, inner1, outer1, -(d + e), d + e) : (y1, -outer1, -inner1, -(d + e), d + e));
                }
                Bulge(0.44f, 0.52f, 0.012f, puff, c);
                Bulge(0.518f, 0.66f, puff, puff - 0.004f, c);
                Bulge(0.658f, 0.77f, puff - 0.004f, 0.01f, c);
                foreach (float x in (float[])[-0.6f, 0, 0.6f])
                {
                    float at = side * f.HipX + x * w0;
                    b.Box(at - 0.007f, at + 0.007f, 0.515f, 0.665f, -(d + puff + 0.002f), -(d + 0.01f), trim);
                    b.Box(at - 0.007f, at + 0.007f, 0.515f, 0.665f, d + 0.01f, d + puff + 0.002f, trim);
                }
                b.Side(side, f.HipX + w0, f.HipX + w0 + puff + 0.002f, 0.515f, 0.665f, -0.007f, 0.007f, trim);
            }
            if (breeches) Limb(b, f, side, w0 + 0.012f, 0.4f, 0.446f, d + 0.012f, trim); // Kniebund
            if (t.Has(Trimming.Patched) && !girded)
            {
                if (t.Main == Fab.LeatherTan) // Reithose: Lederbesatz innen am Schenkel und am Gesäß
                {
                    b.Side(side, 0.002f, f.HipX + w0 * 0.25f, 0.385f, 0.74f, -(d + g + 0.004f), d + g + 0.004f, second);
                    Limb(b, f, side, w0 + g + 0.003f, 0.374f, 0.392f, d + g + 0.003f, second);
                }
                else if (side < 0) b.Box(-f.HipX - 0.055f, -f.HipX + 0.05f, 0.45f, 0.56f, -(d + g + 0.005f), -d, second); // geflicktes Knie
                else b.Box(f.HipX - 0.07f, f.HipX + 0.03f, 0.56f, 0.64f, -(d + g + 0.005f), -d, trim);
            }
            OnShin(b, f, side);
            var low = breeches ? second : c;
            float lg = breeches ? 0.004f : g;
            Limb(b, f, side, sw + lg, tight || breeches ? 0.05f : 0.094f, 0.432f, sd + lg, low.Dark(0.04f));
            if (tight || breeches) Limb(b, f, side, half + 0.003f, 0.002f, 0.071f, -(front + 0.029f), back + 0.003f, low.Dark(0.04f)); // Strumpf mit Fuß
            else if (t.Has(Trimming.Pointed) && !boots && !girded) // Schlag
            {
                float inner = 0.004f, a = 0.034f;
                (float, float, float, float, float) Row(float y, float w) => side > 0 ? (y, MathF.Max(inner, f.HipX - sw - w), f.HipX + sw + w, -(sd + w), sd + w)
                    : (y, -(f.HipX + sw + w), -MathF.Max(inner, f.HipX - sw - w), -(sd + w), sd + w);
                b.Drop(c.Dark(0.04f), Row(0.045f, a), Row(0.3f, g));
                b.Drop(c.Dark(0.3f), Row(0.043f, a + 0.003f), Row(0.06f, a + 0.0012f));
            }
            else if (t.Has(Trimming.Laced)) // Lederriemen um die Waden
                foreach (float y in (float[])[0.15f, 0.225f, 0.3f]) Limb(b, f, side, sw + g + 0.005f, y, y + 0.02f, sd + g + 0.005f, trim);
            else if (!boots) Limb(b, f, side, sw + g + 0.004f, 0.098f, t.Has(Trimming.Wide) ? 0.118f : 0.132f, sd + g + 0.004f, t.Has(Trimming.Patched) ? trim : c.Dark(0.22f));
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Füße ----------------

    private static void GarbFeet(Builder b, Frame f, Outfit o, Garb s)
    {
        if (s.Look != Fashion.None) { FashionFeet(b, f, o, s); return; }
        var main = Paint(o, FeetSlot, s.Main);
        var second = Paint(o, FeetSlot, s.Second);
        var trim = Paint(o, FeetSlot, s.Trim);
        float sw = f.Thigh - 0.011f, sd = f.ThighDeep - 0.012f;
        var (half, front, back) = FootOf(f);
        bool shins = o.Armor[ArmorSpot.Shins].Any;
        for (int side = -1; side <= 1; side += 2)
        {
            OnShin(b, f, side);
            float x = side * f.HipX;
            void Toe(Cloth c, params (float Y, float Half, float Z0, float Z1)[] rows) => b.Drop(c, Array.ConvertAll(rows, r => (r.Y, x - r.Half, x + r.Half, -r.Z0, -r.Z1)));
            switch (s.Cut)
            {
                case GarbCut.Shoe:
                    Limb(b, f, side, half + 0.008f, 0.001f, 0.08f, -(front + 0.034f), back + 0.012f, main);
                    Limb(b, f, side, half + 0.011f, -0.004f, 0.014f, -(front + 0.038f), back + 0.015f, second.Dark(0.25f));
                    Limb(b, f, side, sw + 0.003f, 0.072f, 0.108f, sd + 0.003f, second);
                    if (s.Has(Trimming.Pointed)) // hochgebogene Spitze mit Schelle
                    {
                        Toe(main, (0.004f, half, front + 0.09f, front), (0.05f, half * 0.7f, front + 0.12f, front), (0.085f, half * 0.4f, front + 0.142f, front + 0.075f), (0.13f, 0.014f, front + 0.135f, front + 0.108f));
                        Toe(trim, (0.122f, 0.012f, front + 0.134f, front + 0.106f), (0.136f, 0.017f, front + 0.14f, front + 0.1f), (0.154f, 0.012f, front + 0.134f, front + 0.106f));
                        Limb(b, f, side, sw + 0.012f, 0.094f, 0.12f, sd + 0.012f, second);
                    }
                    else if (s.Has(Trimming.Buckle))
                    {
                        Toe(second, (0.078f, 0.05f, front + 0.004f, front - 0.05f), (0.1f, 0.036f, front - 0.012f, front - 0.05f));
                        Toe(trim, (0.079f, 0.027f, front + 0.01f, front - 0.03f), (0.094f, 0.027f, front, front - 0.03f));
                        Toe(second.Dark(0.3f), (0.08f, 0.015f, front + 0.0125f, front - 0.03f), (0.092f, 0.015f, front + 0.0045f, front - 0.03f));
                    }
                    else
                    {
                        Limb(b, f, side, half + 0.0095f, 0.05f, 0.062f, -(front - 0.03f), back + 0.0135f, second);
                        if (s.Has(Trimming.Laced)) foreach (float z in (float[])[0.012f, -0.014f]) Toe(trim, (0.078f, 0.032f, front + z + 0.007f, front + z - 0.007f), (0.088f, 0.032f, front + z + 0.007f, front + z - 0.007f));
                        else Toe(second, (0.078f, 0.04f, front - 0.002f, front - 0.04f), (0.092f, 0.036f, front - 0.008f, front - 0.04f));
                    }
                    break;
                case GarbCut.Boot:
                    bool high = s.Has(Trimming.Long), fur = s.Has(Trimming.FurTrim);
                    float w = MathF.Max(0.013f, GarbOrLeg(o.Trousers) + 0.005f), top = high ? 0.376f : 0.25f;
                    Limb(b, f, side, sw + w, 0.07f, top, sd + w, main);
                    Limb(b, f, side, half + 0.012f, 0.002f, 0.098f, -(front + 0.04f), sd + w - 0.004f, main);
                    Limb(b, f, side, half + 0.016f, -0.004f, 0.016f, -(front + 0.045f), sd + w + 0.003f, Paint(o, FeetSlot, Fab.LeatherBlack));
                    if (!shins) // Umschlag oder Rand
                    {
                        if (fur) Limb(b, f, side, sw + w + 0.012f, top - 0.056f, top + 0.006f, sd + w + 0.012f, second);
                        else if (s.Has(Trimming.Cuff)) Limb(b, f, side, sw + w + 0.01f, top - 0.09f, top + 0.004f, sd + w + 0.01f, second);
                        else Limb(b, f, side, sw + w + 0.004f, top - 0.02f, top + 0.004f, sd + w + 0.004f, second);
                    }
                    if (s.Has(Trimming.Buckle))
                    {
                        Limb(b, f, side, sw + w + 0.004f, 0.108f, 0.134f, sd + w + 0.004f, second.Dark(0.3f));
                        b.Side(side, f.HipX + sw + w, f.HipX + sw + w + 0.009f, 0.104f, 0.138f, -0.018f, 0.018f, trim);
                    }
                    else if (s.Has(Trimming.Laced) && fur) foreach (float y in (float[])[0.12f, 0.19f, 0.26f]) Limb(b, f, side, sw + w + 0.004f, y, y + 0.016f, sd + w + 0.004f, trim);
                    else if (s.Has(Trimming.Laced))
                    {
                        for (float y = 0.11f; y < top - 0.04f; y += 0.034f) b.Box(x - 0.034f, x + 0.034f, y, y + 0.011f, -(sd + w + 0.006f), -sd, trim.Light(0.25f));
                        Toe(trim, (0.018f, half + 0.013f, front + 0.043f, front - 0.004f), (0.075f, half + 0.013f, front + 0.043f, front - 0.004f), (0.1f, half * 0.8f, front + 0.03f, front)); // Eisenkappe
                    }
                    else if (high) Limb(b, f, side, sw + w + 0.003f, 0.118f, 0.128f, sd + w + 0.003f, second.Dark(0.1f));
                    break;
                case GarbCut.Sandals: // Sohle, Riemen und die Schnürung bis zur Wade
                    Limb(b, f, side, half + 0.01f, -0.004f, 0.018f, -(front + 0.036f), back + 0.012f, second);
                    Limb(b, f, side, half + 0.005f, 0.012f, 0.075f, -(front - 0.004f), -(front - 0.028f), main);
                    Limb(b, f, side, half + 0.004f, 0.012f, 0.073f, -0.04f, -0.018f, main);
                    b.Box(x - 0.012f, x + 0.012f, 0.066f, 0.077f, -(front - 0.01f), -0.03f, main);
                    foreach (float y in (float[])[0.1f, 0.165f, 0.23f, 0.295f]) Limb(b, f, side, sw - 0.002f, y, y + 0.014f, sd - 0.002f, main);
                    foreach (int way in (int[])[-1, 1]) b.Drop(main, (0.1f, x - way * 0.055f - 0.008f, x - way * 0.055f + 0.008f, -(sd + 0.002f), -sd + 0.012f), (0.3f, x + way * 0.055f - 0.008f, x + way * 0.055f + 0.008f, -(sd + 0.002f), -sd + 0.012f));
                    b.Side(side, f.HipX + half, f.HipX + half + 0.012f, 0.03f, 0.05f, -0.038f, -0.02f, trim);
                    break;
                case GarbCut.Socks: // dicke Strümpfe bis zur halben Wade, oben ein Rippenbund
                    float knit = MathF.Max(0.009f, GarbOrLeg(o.Trousers) + 0.004f);
                    Limb(b, f, side, sw + knit, 0.07f, 0.25f, sd + knit, main);
                    Limb(b, f, side, half + 0.006f, 0.001f, 0.094f, -(front + 0.031f), sd + knit - 0.003f, main);
                    Limb(b, f, side, half + 0.009f, -0.002f, 0.05f, -(front + 0.035f), -(front - 0.012f), second); // Spitze und Ferse abgesetzt
                    Limb(b, f, side, half + 0.0085f, -0.002f, 0.056f, back - 0.02f, sd + knit, second);
                    if (!shins) Limb(b, f, side, sw + knit + 0.006f, 0.206f, 0.262f, sd + knit + 0.006f, second);
                    break;
                case GarbCut.Clogs: // aus einem Stück Holz, die Spitze hochgezogen
                    Toe(main, (-0.003f, half + 0.004f, front + 0.026f, -(back + 0.012f)), (0.02f, half + 0.013f, front + 0.05f, -(back + 0.015f)), (0.062f, half + 0.012f, front + 0.052f, -(back + 0.014f)));
                    Toe(main.Light(0.05f), (0.06f, half + 0.011f, front + 0.052f, front - 0.055f), (0.088f, half - 0.004f, front + 0.04f, front - 0.05f), (0.104f, half * 0.4f, front + 0.066f, front - 0.01f));
                    Toe(second, (0.03f, half * 0.55f, front + 0.055f, front), (0.04f, half * 0.55f, front + 0.055f, front));
                    Limb(b, f, side, sw - 0.002f, 0.058f, 0.086f, sd - 0.004f, trim);
                    break;
            }
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    private static float GarbOrLeg(ushort trousers) => Wardrobe.Info(trousers) is { Cut: GarbCut.Skirt } ? 0 : LegThick(trousers);

    // ---------------- Hände ----------------

    private static void GarbHands(Builder b, Frame f, Outfit o, Garb h)
    {
        if (h.Look != Fashion.None) { FashionHands(b, f, o, h); return; }
        const int slot = Garments.HandsSlot;
        var main = Paint(o, slot, h.Main);
        var second = Paint(o, slot, h.Second);
        var trim = Paint(o, slot, h.Trim);
        bool cuff = !ArmoredSleeves(o) && o.Coat == 0;
        float over = 0.013f + (Wardrobe.Info(o.Shirt) is { } s ? s.Has(Trimming.FurTrim) ? 0.014f : 0 : 0); // über dem Bündchen des Hemds
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            if (h.Cut == GarbCut.Cuffs)
            {
                if (!cuff) continue;
                ArmHull(b, f, over + 0.004f, -0.52f, -0.41f, main);
                ArmHull(b, f, over + 0.008f, -0.526f, -0.508f, second);
                b.Side(side, f.Arm + over, f.Arm + over + 0.012f, -0.475f, -0.455f, -0.02f, 0, trim);
                continue;
            }
            b.Mid(f.Arm - 0.004f, -0.62f, -0.5f, -(f.Arm + 0.006f), f.Arm - 0.016f, main);
            if (h.Cut == GarbCut.Mittens)
            {
                float w = f.Hand + 0.017f;
                b.Mid(w, -0.758f, -0.6f, -0.112f, 0.06f, main);
                b.Side(-side, w - 0.016f, w + 0.026f, -0.706f, -0.628f, -0.122f, -0.05f, main.Dark(0.06f));
                if (main.Pattern == FigurePattern.None) // gestrickt, mit einem Streifen quer über den Handrücken
                {
                    b.Mid(w + 0.0025f, -0.69f, -0.672f, -0.1145f, 0.0625f, second);
                    b.Mid(w + 0.0025f, -0.655f, -0.645f, -0.1145f, 0.0625f, second);
                }
                b.Mid(w + 0.007f, -0.624f, -0.584f, -0.119f, 0.067f, second);
                if (cuff) ArmHull(b, f, over + 0.002f, -0.59f, -0.49f, main.Dark(0.1f));
                continue;
            }
            Fist(b, f, side, main.Color, 0.007f, main.Grain);
            if (!cuff) continue;
            if (h.Has(Trimming.Long)) // weite Stulpe
            {
                float a = f.Arm;
                b.Drop(main.Dark(0.08f), (-0.6f, -(a - 0.012f), a - 0.012f, -(a - 0.002f), a - 0.02f), (-0.5f, -(a + over + 0.006f), a + over + 0.006f, -(a + over + 0.009f), a + over - 0.005f),
                    (-0.36f, -(a + over + 0.018f), a + over + 0.018f, -(a + over + 0.02f), a + over + 0.008f));
                ArmHull(b, f, over + 0.021f, -0.378f, -0.354f, second);
                foreach (float z in (float[])[-0.03f, 0.03f]) b.Side(side, a, a + over + 0.019f, -0.44f, -0.424f, z - 0.008f, z + 0.008f, trim);
                continue;
            }
            ArmHull(b, f, over, -0.54f, -0.47f, main.Dark(0.05f));
            ArmHull(b, f, over + 0.003f, -0.484f, -0.466f, trim);
            b.Mid(0.007f, -0.68f, -0.61f, -0.0965f, -0.08f, trim); // Ziernaht auf dem Handrücken
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- der Arm in der Ich-Sicht ----------------

    /// <summary>Ärmel aus der Garderobe am eigenen Arm; gibt zurück, wie dick er aufträgt, 0 bei bloßem Unterarm.</summary>
    private static float GarbSleeve(List<ArmRing> rings, Outfit o, bool armored)
    {
        int slot = o.Coat != 0 ? Garments.CoatSlot : ShirtSlot;
        if (Wardrobe.Info(o.Coat != 0 ? o.Coat : o.Shirt) is not { } g || g.Cut == GarbCut.Shirt && g.Has(Trimming.Short)) return 0;
        var main = Paint(o, slot, g.Cut == GarbCut.Vest ? g.Second : g.Main);
        var second = Paint(o, slot, g.Second);
        bool coat = g.Cut == GarbCut.Coat, fur = g.Has(Trimming.FurTrim);
        float wide = coat ? 1.1f : 0.98f + GarbTorso(g, true) * 5;
        rings.Add(new ArmRing(wide, 0, 0.44f, main.Color.Darkened(0.04f), main.Grain, NearCloth(main.Pattern)));
        if (armored) return wide;
        if (g.Has(Trimming.Striped))
            for (float y = 0.05f; y < 0.39f; y += 0.058f) rings.Add(new ArmRing(wide + 0.02f, y, y + 0.024f, second.Color, second.Grain));
        if (g.Has(Trimming.Wide) || coat && g.Has(Trimming.Open)) rings.Add(new ArmRing(wide + 0.16f, 0.26f, 0.4425f, main.Color, main.Grain, main.Pattern));
        if (coat || g.Has(Trimming.Cuff))
        {
            var c = coat && g.Has(Trimming.Buttons) && g.Has(Trimming.Long) ? main.Dark(0.12f) : g.Has(Trimming.Parti) ? main : second;
            rings.Add(new ArmRing(wide + (fur ? 0.19f : g.Has(Trimming.Wide) || g.Has(Trimming.Open) ? 0.2f : 0.11f), fur ? 0.376f : 0.396f, 0.4435f, c.Color, c.Grain, c.Pattern));
        }
        else rings.Add(new ArmRing(wide + 0.08f, 0.41f, 0.442f, main.Color.Darkened(0.2f), main.Grain, NearCloth(main.Pattern)));
        return wide;
    }

    /// <summary>Glatter Stoff zeigt am eigenen Arm, so nah am Auge, sein Gewebe und ein paar Falten.</summary>
    private static FigurePattern NearCloth(FigurePattern pattern) => pattern == FigurePattern.None ? FigurePattern.Woven : pattern;

    private static ArmDress? GarbHand(List<ArmRing> rings, Outfit o, float wide, Color skin)
    {
        if (Wardrobe.Info(o.Hands) is not { } g) return null;
        var main = Paint(o, Garments.HandsSlot, g.Main);
        var second = Paint(o, Garments.HandsSlot, g.Second);
        bool cuff = !ArmoredSleeves(o) && o.Coat == 0;
        if (g.Cut == GarbCut.Cuffs)
        {
            if (cuff) rings.Add(new ArmRing(wide + 0.24f, 0.36f, 0.443f, main.Color, main.Grain));
            if (cuff) rings.Add(new ArmRing(wide + 0.28f, 0.426f, 0.4445f, second.Color, second.Grain));
            return new ArmDress(rings, skin, 0.4f, 0);
        }
        if (cuff && g.Cut == GarbCut.Gloves)
        {
            rings.Add(new ArmRing(wide + (g.Has(Trimming.Long) ? 0.34f : 0.24f), g.Has(Trimming.Long) ? 0.31f : 0.4f, 0.4435f, main.Color.Darkened(0.08f), main.Grain));
            var edge = g.Has(Trimming.Long) ? second : Paint(o, Garments.HandsSlot, g.Trim);
            rings.Add(new ArmRing(wide + (g.Has(Trimming.Long) ? 0.4f : 0.28f), g.Has(Trimming.Long) ? 0.306f : 0.396f, g.Has(Trimming.Long) ? 0.328f : 0.41f, edge.Color, edge.Grain));
        }
        else if (g.Cut == GarbCut.Mittens) rings.Add(new ArmRing(wide + 0.26f, 0.405f, 0.4445f, second.Color, second.Grain, second.Pattern));
        return new ArmDress(rings, main.Color, main.Grain, g.Cut == GarbCut.Mittens ? 0.014f : 0.005f, NearCloth(main.Pattern));
    }
}
