using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>Woran ein Klötzchen der Figur hängt. Die Knie hängen an den Hüften, alles andere am Rumpf (die Rockbahnen an eigenen Gelenken neben den Hüften).</summary>
internal enum Bone { Body, ShoulderRight, ShoulderLeft, HipRight, HipLeft, KneeRight, KneeLeft, SkirtRight, SkirtLeft, CloakRight, CloakLeft, CloakSeat }

/// <summary>
/// Ein Klötzchen der Figur; die Ecken im Rahmen seines Gelenks. Mit einer <paramref name="Shape"/> ist es kein Quader, sondern ein rundes
/// Stück, das diesen Raum ausfüllt (Kuppeln, Krempen, Hörner, siehe PlayerModel.Round.cs).
/// </summary>
internal readonly record struct Cuboid(Bone Bone, Vector3 Min, Vector3 Max, Color Color, float Grain, FigurePattern Pattern = FigurePattern.None,
    RoundShape? Shape = null);

/// <summary>Was die Figur trägt: Kleidung als Kennung (Felder von <see cref="ArmorRules"/>), Rüstung je Stelle und Schicht aus ihren Teilen.</summary>
internal readonly record struct Outfit(ushort Hat, ushort Shirt, ushort Trousers, ushort Shoes, ArmorSet Armor, ushort Lamp = 0,
    ushort Hands = 0, ushort Coat = 0, ushort Shoulder = 0, ushort Face = 0, ushort Neck = 0, ushort Wrist = 0, ushort Waist = 0, ushort Emblem = 0)
{
    /// <summary>Farbe gefärbter Leinenstücke je Feld, null: keines ist gefärbt.</summary>
    public Dye?[]? Dyes { get; init; }

    public Dye? DyeAt(int slot) => Dyes?[slot];

    public static Outfit Of(IReadOnlyList<ushort>? worn, IReadOnlyList<ItemStack>? parts = null)
    {
        Dye?[]? dyes = null;
        ushort At(int slot)
        {
            if (worn is null || slot >= worn.Count) return 0;
            var (id, dye) = Core.Content.Wardrobe.FromLook(worn[slot]);
            if (dye is not null) (dyes ??= new Dye?[ArmorRules.Slots])[slot] = dye;
            return id;
        }
        ushort Cloth(ArmorPiece piece) => At(ArmorRules.ClothingFirst + (int)piece);
        ushort shirt = Cloth(ArmorPiece.Chest), coat = At(Garments.CoatSlot), shoulder = At(Garments.ShoulderSlot);
        // Mantel und Grasumhang liegen in eigenen Feldern; wer sie noch im Feld des Hemds führt (Händler), trägt sie genauso
        if (shirt == ItemIds.FurCoat && coat == 0) (coat, shirt) = (shirt, 0);
        if (shirt == ItemIds.GrassCape && shoulder == 0) (shoulder, shirt) = (shirt, 0);
        var o = new Outfit(Cloth(ArmorPiece.Helmet), shirt, Cloth(ArmorPiece.Legs), Cloth(ArmorPiece.Boots), ArmorSet.Of(parts),
            At(Selfcraft.Core.World.Outfit.HeadlampSlot), At(Garments.HandsSlot), coat, shoulder, At(Garments.FaceSlot),
            At(Core.Content.DecoJewels.NeckSlot), At(Core.Content.DecoJewels.WristSlot),
            At(Core.Content.Wardrobe.WaistSlot), At(Core.Content.Wardrobe.EmblemSlot));
        return o with { Dyes = dyes };
    }
}

/// <summary>
/// Die Form der Spielerfigur als Liste von Klötzchen: nur Rechnerei, ohne Knoten (so lässt sie sich auch ohne Godot prüfen).
/// Maße in Blöcken: Füße bei y = 0, Blick nach −Z, rechts ist +X. Zwei Flächen mit derselben Richtung liegen nie in einer Ebene,
/// sonst flimmern sie; Aufgesetztes steht darum immer ein paar Millimeter vor. Darum hat auch jede Schicht (Haut, Unterwäsche,
/// Kleidung, Rüstung) ihre eigene Dicke: was darüberliegt, ist ein Stück dicker.
/// Hier der bloße Körper in Unterwäsche; die Kleidung steht in PlayerModel.Clothing.cs, die Rüstung in PlayerModel.Armor.cs,
/// Rundes für den Kopf in PlayerModel.Round.cs.
/// </summary>
internal static partial class PlayerShapes
{
    private const float HipHeight = 0.76f, KneeBelowHip = 0.36f, ShoulderHeight = 1.38f;

    public static readonly Color Linen = new(0.87f, 0.83f, 0.72f);
    private static readonly Color Leather = new(0.3f, 0.2f, 0.12f);
    private static readonly Color Brass = new(0.8f, 0.65f, 0.3f);
    private static readonly Color Horn = new(0.86f, 0.8f, 0.66f); // Knöpfe

    /// <summary>Die Maße einer Statur, Breiten und Tiefen jeweils halb (von der Mitte aus).</summary>
    private readonly record struct Frame(
        float Chest, float ChestDeep, float Waist, float WaistDeep, float Hip, float HipDeep, float Yoke, float Neck,
        float Arm, float Hand, float ShoulderX, float HipX, float Thigh, float ThighDeep);

    private static readonly Frame BroadFrame = new(
        Chest: 0.27f, ChestDeep: 0.145f, Waist: 0.235f, WaistDeep: 0.125f, Hip: 0.245f, HipDeep: 0.135f, Yoke: 0.28f, Neck: 0.09f,
        Arm: 0.08f, Hand: 0.055f, ShoulderX: 0.355f, HipX: 0.13f, Thigh: 0.1075f, ThighDeep: 0.1225f);

    private static readonly Frame SlimFrame = new(
        Chest: 0.215f, ChestDeep: 0.125f, Waist: 0.172f, WaistDeep: 0.103f, Hip: 0.213f, HipDeep: 0.12f, Yoke: 0.225f, Neck: 0.072f,
        Arm: 0.065f, Hand: 0.047f, ShoulderX: 0.301f, HipX: 0.11f, Thigh: 0.09f, ThighDeep: 0.107f);

    private static Frame FrameOf(BodyBuild build) => build == BodyBuild.Slim ? SlimFrame : BroadFrame;

    /// <summary>Halbe Breite eines bloßen Arms mit Ärmel-Grundmaß; danach rückt der Schild nach außen, wenn mehr daran hängt.</summary>
    public static float ArmHalf(BodyBuild build) => FrameOf(build).Arm + 0.005f;

    public static Color ColorOf(Appearance look, Feature feature)
    {
        int rgb = look.Rgb(feature);
        return new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
    }

    /// <summary>Lage eines Gelenks gegenüber dem, woran es hängt.</summary>
    public static Vector3 JointAt(Bone bone, BodyBuild build)
    {
        var f = FrameOf(build);
        return bone switch
        {
            Bone.ShoulderRight => new Vector3(f.ShoulderX, ShoulderHeight, 0),
            Bone.ShoulderLeft => new Vector3(-f.ShoulderX, ShoulderHeight, 0),
            Bone.HipRight or Bone.SkirtRight or Bone.CloakRight => new Vector3(f.HipX, HipHeight, 0),
            Bone.HipLeft or Bone.SkirtLeft or Bone.CloakLeft => new Vector3(-f.HipX, HipHeight, 0),
            Bone.KneeRight or Bone.KneeLeft => new Vector3(0, -KneeBelowHip, 0),
            Bone.CloakSeat => new Vector3(0, HipHeight, 0),
            _ => Vector3.Zero,
        };
    }

    /// <summary>Kniebeuge zum Hüftwinkel (Rad, positiv = Bein vorn): das hintere Bein winkelt den Unterschenkel nach hinten an.</summary>
    public static float KneeBend(float hip) => -(MathF.Max(0, -hip) * 0.55f + MathF.Abs(hip) * 0.08f);

    /// <summary>Die Rockbahnen von Mantel, Kettenhemd und Co. schwingen etwas weniger als die Beine darunter.</summary>
    public const float SkirtSwing = 0.8f;

    /// <param name="worn">Getragenes je Feld von <see cref="ArmorRules"/> (0 oder null = nichts); davon zählt hier die Kleidung.</param>
    /// <param name="parts">Alle Teile der angezogenen Rüstung (<see cref="ArmorRules.Parts"/>).</param>
    public static List<Cuboid> Build(Appearance look, IReadOnlyList<ushort>? worn = null, IReadOnlyList<ItemStack>? parts = null)
    {
        var b = new Builder();
        var f = FrameOf(look.Build);
        var o = Outfit.Of(worn, parts);
        var skin = ColorOf(look, Feature.Skin);
        Body(b, look, f, skin);
        Head(b, look, f, o);
        for (int side = -1; side <= 1; side += 2)
        {
            Leg(b, look, f, side, skin);
            Arm(b, f, side, skin);
        }
        TorsoClothing(b, f, o);
        LegClothing(b, f, o);
        FootClothing(b, f, o);
        BodyArmor(b, f, o);
        LegArmor(b, f, o);
        WaistWear(b, f, o); // PlayerModel.Wardrobe.Over.cs: Gürtel und Schürzen
        ShoulderWear(b, f, o); // PlayerModel.Garments.cs: außen über allem
        HandWear(b, f, o);
        Jewels(b, f, o); // PlayerModel.Jewels.cs: Hals und Handgelenk
        EmblemWear(b, f, o); // PlayerModel.Wardrobe.Over.cs: Anstecker, zuoberst
        return Separate(b.List, look.Build);
    }

    /// <summary>
    /// Gegen Flimmern: liegen zwei Flächen gleicher Richtung (in Ruhe) fast in einer Ebene und überdecken sich, rückt die des
    /// später gebauten, also weiter außen liegenden Klötzchens ein Stück vor. Die vielen Schichten der Rüstung träfen sich sonst
    /// trotz der kleinen Unterschiede aus <see cref="Builder.Box"/>.
    /// </summary>
    private static List<Cuboid> Separate(List<Cuboid> list, BodyBuild build)
    {
        const float near = 0.0004f, step = 0.0005f, overlap = 0.002f;
        Vector3 Rest(Bone bone) => bone switch
        {
            Bone.Body => Vector3.Zero,
            Bone.KneeRight => JointAt(Bone.HipRight, build) + JointAt(bone, build),
            Bone.KneeLeft => JointAt(Bone.HipLeft, build) + JointAt(bone, build),
            _ => JointAt(bone, build),
        };
        var min = new Vector3[list.Count];
        var max = new Vector3[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            var at = Rest(list[i].Bone);
            (min[i], max[i]) = (list[i].Min + at, list[i].Max + at);
            bool moved = false;
            for (int k = 0; k < 3; k++)
            {
                int m = (k + 1) % 3, n = (k + 2) % 3;
                bool Over(int j) => MathF.Min(max[i][m], max[j][m]) - MathF.Max(min[i][m], min[j][m]) > overlap
                    && MathF.Min(max[i][n], max[j][n]) - MathF.Max(min[i][n], min[j][n]) > overlap;
                for (int j = 0; j < i; j++)
                    if (MathF.Abs(max[i][k] - max[j][k]) < near && Over(j))
                    {
                        max[i][k] += step;
                        (moved, j) = (true, -1); // die neue Lage noch einmal gegen alle prüfen
                    }
                for (int j = 0; j < i; j++)
                    if (MathF.Abs(min[i][k] - min[j][k]) < near && Over(j))
                    {
                        min[i][k] -= step;
                        (moved, j) = (true, -1);
                    }
            }
            if (moved) list[i] = list[i] with { Min = min[i] - at, Max = max[i] - at };
        }
        return list;
    }

    /// <summary>Sammelt Klötzchen; Maße im Rahmen der Figur, <see cref="On"/> rechnet sie auf das Gelenk um.</summary>
    private sealed partial class Builder
    {
        public readonly List<Cuboid> List = new();
        private Bone _bone = Bone.Body;
        private Vector3 _origin;

        /// <summary>Ab hier hängt alles an <paramref name="bone"/>, das in Ruhe bei <paramref name="origin"/> sitzt.</summary>
        public void On(Bone bone, Vector3 origin)
        {
            _bone = bone;
            _origin = origin;
        }

        public void Box(float x0, float x1, float y0, float y1, float z0, float z1, Color color, float grain = 1,
            FigurePattern pattern = FigurePattern.None)
        {
            // Jedes Klötzchen ist rundum um Bruchteile eines Millimeters anders groß: auch wo zwei Stücke gleich weit reichen
            // (Riemen, Halme, die Beine innen), liegen so keine zwei Flächen in einer Ebene.
            var more = Vector3.One * (Step(List.Count) * 0.0009f); // weniger als 1 mm, so bleibt jeder gewollte Vorstand
            List.Add(new Cuboid(_bone, new Vector3(x0, y0, z0) - _origin - more, new Vector3(x1, y1, z1) - _origin + more, color, grain, pattern));
        }

        /// <summary>
        /// Wie <see cref="Box"/>, aber für die vielen gleichen Plättchen (Schuppen, Lamellen, Niete): alle um dasselbe Haar größer,
        /// damit gleich große und gleich gefärbte sich Netz und Stoff teilen. Nebeneinander überdecken sie sich nie in einer Ebene,
        /// vorgestellt sind sie immer um Millimeter.
        /// </summary>
        public void Tile(float x0, float x1, float y0, float y1, float z0, float z1, Color color, float grain = 1)
        {
            var more = Vector3.One * 0.0002f;
            List.Add(new Cuboid(_bone, new Vector3(x0, y0, z0) - _origin - more, new Vector3(x1, y1, z1) - _origin + more, color, grain));
        }

        /// <summary>Eine Zahl von 0 bis 1, die bei Nachbarn in der Reihe weit auseinanderliegt (goldener Schnitt).</summary>
        private static float Step(int i) => i * 0.618034f % 1;

        /// <summary>Mittig um x = 0.</summary>
        public void Mid(float half, float y0, float y1, float z0, float z1, Color color, float grain = 1,
            FigurePattern pattern = FigurePattern.None) =>
            Box(-half, half, y0, y1, z0, z1, color, grain, pattern);

        /// <summary>Auf einer Seite (+1 rechts, −1 links), x als Abstand von der Mitte.</summary>
        public void Side(int side, float inner, float outer, float y0, float y1, float z0, float z1, Color color, float grain = 1,
            FigurePattern pattern = FigurePattern.None) =>
            Box(side > 0 ? inner : -outer, side > 0 ? outer : -inner, y0, y1, z0, z1, color, grain, pattern);

        /// <summary>Spiegelbildlich auf beiden Seiten.</summary>
        public void Both(float inner, float outer, float y0, float y1, float z0, float z1, Color color, float grain = 1,
            FigurePattern pattern = FigurePattern.None)
        {
            Side(1, inner, outer, y0, y1, z0, z1, color, grain, pattern);
            Side(-1, inner, outer, y0, y1, z0, z1, color, grain, pattern);
        }

        /// <summary>
        /// Unter Hüten und Helmen verschwindet, was darüber hinausstünde: alle Klötzchen ab Nummer <paramref name="from"/> werden oben
        /// gekappt, die an der Stirn bei <paramref name="front"/>, die an Seiten und Hinterkopf bei <paramref name="back"/> (Höhe im
        /// Rahmen des Gelenks). Jedes ein wenig anders tief, damit die Schnittflächen nicht in einer Ebene liegen.
        /// </summary>
        public void Clip(int from, float front, float back)
        {
            for (int i = List.Count - 1; i >= from; i--)
            {
                var c = List[i];
                float limit = (c.Min.Z < -0.1f ? front : back) - Step(i - from) * 0.005f;
                if (c.Min.Y >= limit - 0.006f) List.RemoveAt(i);
                else if (c.Max.Y > limit) List[i] = c with { Max = new Vector3(c.Max.X, limit, c.Max.Z) };
            }
        }
    }

    // ---------------- Rumpf ----------------

    /// <summary>Eine Hülle um den Rumpf, <paramref name="g"/> dicker als die Haut, ab der Höhe <paramref name="bottom"/> bis zum Hals.</summary>
    private static void Shell(Builder b, Frame f, float g, float bottom, Color color, float grain = 1, FigurePattern pattern = FigurePattern.None)
    {
        float yoke = f.ChestDeep - 0.012f + g, nape = f.ChestDeep - 0.035f + g;
        b.Mid(f.Waist + g, bottom, 1.13f + g * 0.3f, -(f.WaistDeep + g), f.WaistDeep + g, color, grain, pattern);
        b.Mid(f.Chest + g, 1.112f - g * 0.3f, 1.375f + g * 0.4f, -(f.ChestDeep + g), f.ChestDeep + g, color, grain, pattern);
        b.Mid(f.Yoke + g, 1.36f - g * 0.2f, 1.43f + g * 0.6f, -yoke, yoke, color, grain, pattern);
        b.Mid(f.Yoke - 0.06f + g * 0.6f, 1.418f - g * 0.1f, 1.448f + g, -nape, nape, color, grain, pattern);
    }

    /// <summary>
    /// Ein Streifen vorn auf dem Rumpf, der seiner Form folgt: <paramref name="lift"/> vor der jeweiligen Vorderfläche einer Hülle
    /// der Dicke <paramref name="g"/>.
    /// </summary>
    private static void Front(Builder b, Frame f, float g, float x0, float x1, float y0, float y1, float lift, Color color, float grain = 1)
    {
        // die Grenzen liegen neben den Kanten der Rumpfstücke, damit nichts in einer Ebene liegt
        Span<(float Low, float High, float Deep)> parts =
        [
            (0.8f, 1.117f, f.WaistDeep), (1.117f, 1.378f, f.ChestDeep), (1.378f, 1.5f, f.ChestDeep - 0.012f),
        ];
        foreach (var (low, high, deep) in parts)
        {
            float from = MathF.Max(y0, low), to = MathF.Min(y1, high);
            if (to - from < 0.001f) continue;
            float z = -(deep + g + lift);
            b.Box(x0, x1, from, to, z, z + 0.016f, color, grain);
        }
    }

    /// <summary>Der bloße Rumpf: Unterhose mit Bund, Haut mit Nabel und bei der schlanken Statur ein schlichtes Brustband.</summary>
    private static void Body(Builder b, Appearance look, Frame f, Color skin)
    {
        var under = ColorOf(look, Feature.Underwear);
        var hem = under.Darkened(0.2f);
        b.On(Bone.Body, Vector3.Zero);
        b.Mid(f.Hip, 0.73f, 0.915f, -f.HipDeep, f.HipDeep, under, 0.6f);
        b.Mid(f.Hip + 0.004f, 0.884f, 0.919f, -(f.HipDeep + 0.004f), f.HipDeep + 0.004f, hem, 0.6f);
        Shell(b, f, 0, 0.9f, skin, 0.4f);
        b.Mid(0.008f, 0.975f, 0.992f, -(f.WaistDeep + 0.002f), -f.WaistDeep + 0.01f, skin.Darkened(0.25f), 0);
        if (look.Build != BodyBuild.Slim) return;
        float deep = f.ChestDeep + 0.004f;
        b.Mid(f.Chest + 0.004f, 1.19f, 1.297f, -deep, deep, under, 0.6f);
        b.Mid(f.Chest + 0.006f, 1.188f, 1.205f, -(deep + 0.002f), deep + 0.002f, hem, 0.6f);
        b.Both(0.084f, 0.106f, 1.296f, 1.431f, -(f.ChestDeep - 0.008f), f.ChestDeep - 0.008f, under, 0.6f); // Träger
        b.Both(0.084f, 0.106f, 1.42f, 1.452f, -(f.ChestDeep - 0.028f), f.ChestDeep - 0.028f, under, 0.6f); // auf der Schulter schmaler, sonst schauen sie aus dem Hemd
        b.Both(0.084f, 0.106f, 1.296f, 1.376f, -deep, -f.ChestDeep + 0.02f, under, 0.6f);
    }

    // ---------------- Beine ----------------

    /// <summary>Halbe Breite und Tiefe (vorn, hinten) eines bloßen Fußes; die Zehen stehen noch davor.</summary>
    private static (float Half, float Front, float Back) FootOf(Frame f) => (f.Thigh - 0.017f, f.ThighDeep + 0.023f, f.ThighDeep - 0.024f);

    /// <summary>Ein Klötzchen um ein Bein (x um die Hüftmitte); innen nie über die Körpermitte, sonst lägen die Beine ineinander.</summary>
    private static void Limb(Builder b, Frame f, int side, float half, float y0, float y1, float z0, float z1, Color color, float grain = 1,
        FigurePattern pattern = FigurePattern.None)
    {
        float inner = f.HipX - half;
        if (inner < 0.003f) inner = 0.003f - (0.003f - inner) * 0.13f; // gestaucht, aber je Breite verschieden tief
        b.Side(side, inner, f.HipX + half, y0, y1, z0, z1, color, grain, pattern);
    }

    private static void OnThigh(Builder b, Frame f, int side) => b.On(side > 0 ? Bone.HipRight : Bone.HipLeft, new Vector3(side * f.HipX, HipHeight, 0));

    private static void OnShin(Builder b, Frame f, int side) =>
        b.On(side > 0 ? Bone.KneeRight : Bone.KneeLeft, new Vector3(side * f.HipX, HipHeight - KneeBelowHip, 0));

    private static void OnSkirt(Builder b, Frame f, int side) =>
        b.On(side > 0 ? Bone.SkirtRight : Bone.SkirtLeft, new Vector3(side * f.HipX, HipHeight, 0));

    /// <summary>Der lange Teil eines Umhangs: geht wie ein Rock mit, legt sich beim Sitzen aber nicht unter die Schenkel (PlayerModel.Wardrobe.Pose.cs).</summary>
    private static void OnCloak(Builder b, Frame f, int side) =>
        b.On(side > 0 ? Bone.CloakRight : Bone.CloakLeft, new Vector3(side * f.HipX, HipHeight, 0));

    private static void OnArm(Builder b, int side) => b.On(side > 0 ? Bone.ShoulderRight : Bone.ShoulderLeft, Vector3.Zero);

    private static void Leg(Builder b, Appearance look, Frame f, int side, Color skin)
    {
        var under = ColorOf(look, Feature.Underwear);
        float w = f.Thigh, d = f.ThighDeep;

        // Oberschenkel mit dem kurzen Bein der Unterhose
        OnThigh(b, f, side);
        Limb(b, f, side, w - 0.004f, 0.38f, 0.775f, -(d - 0.004f), d - 0.004f, skin, 0.4f);
        Limb(b, f, side, w + 0.002f, 0.665f, 0.745f, -(d + 0.002f), d + 0.002f, under, 0.6f);

        // Unterschenkel, Knöchel und der nackte Fuß mit angedeuteten Zehen hängen am Knie
        OnShin(b, f, side);
        float sw = w - 0.011f, sd = d - 0.012f;
        Limb(b, f, side, sw - 0.006f, 0.12f, 0.43f, -(sd - 0.006f), sd - 0.006f, skin, 0.4f);
        Limb(b, f, side, sw - 0.016f, 0.05f, 0.15f, -(sd - 0.022f), sd - 0.022f, skin, 0.4f);
        var (half, front, back) = FootOf(f);
        Limb(b, f, side, half, 0, 0.068f, -front, back, skin, 0.4f);
        // vier Zehen, der große innen
        float o = -half + 0.002f;
        for (int i = 0; i < 4; i++)
        {
            float wide = half * (i == 0 ? 0.66f : 0.38f), x0 = f.HipX + o, x1 = x0 + wide;
            float tip = front + 0.028f - (i == 0 ? 0 : 0.003f + i * 0.004f);
            b.Side(side, x0, x1, 0.002f + i * 0.0004f, 0.038f - i * 0.002f, -tip, -front + 0.006f, skin.Darkened(0.05f), 0.4f);
            o += wide + half * 0.06f;
        }
    }

    // ---------------- Arme ----------------

    /// <summary>
    /// Ein bloßer Arm im Rahmen seiner Schulter: Schulter, Oberarm, Unterarm und die Faust mit Daumen. Die Faust umschließt den Punkt
    /// (0, −0,7, −0,06), dort hängt, was die Figur hält.
    /// </summary>
    private static void Arm(Builder b, Frame f, int side, Color skin)
    {
        OnArm(b, side);
        float a = f.Arm;
        b.Mid(a + 0.002f, -0.042f, 0.056f, -(a - 0.003f), a - 0.003f, skin, 0.4f);
        b.Mid(a - 0.009f, -0.31f, -0.02f, -(a - 0.012f), a - 0.012f, skin, 0.4f);
        b.Mid(a - 0.014f, -0.5f, -0.285f, -(a - 0.006f), a - 0.022f, skin, 0.4f);
        b.Mid(a - 0.026f, -0.615f, -0.49f, -0.07f, 0.035f, skin, 0.4f);
        Fist(b, f, side, skin, 0, 0.4f);
    }

    /// <summary>Faust, eingerollte Finger und Daumen; <paramref name="grow"/> macht daraus einen Handschuh darüber.</summary>
    private static void Fist(Builder b, Frame f, int side, Color color, float grow, float grain)
    {
        float h = f.Hand + grow;
        b.Mid(h, -0.724f - grow, -0.602f + grow, -0.087f - grow, 0.045f + grow, color, grain);
        b.Mid(h + 0.002f, -0.742f - grow, -0.69f + grow * 0.5f, -0.097f - grow, -0.028f + grow, color.Darkened(0.07f), grain); // eingerollte Finger
        b.Side(-side, h - 0.016f, h + 0.012f, -0.694f, -0.628f, -0.103f - grow, -0.06f, color.Darkened(0.03f), grain); // Daumen zum Körper hin
    }
}
